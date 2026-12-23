#if DEBUG
using ExShrinkSidebar.Core.Dock;
using ExShrinkSidebar.Platform;
using ExShrinkSidebar.Services;
using ExShrinkSidebar.Localization;
using ExShrinkSidebar.Models;
using ExShrinkSidebar.UI.Views.EditConfigView;
using ExShrinkSidebar.UI.Views.MainWindow;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Button = System.Windows.Controls.Button;
using TextBox = System.Windows.Controls.TextBox;
using Point = System.Windows.Point;
using ComboBox = System.Windows.Controls.ComboBox;

namespace ExShrinkSidebar;

internal static partial class UiAcceptance
{
    /// <summary>查找已实例化的模板内容，排除折叠的备用操作入口。</summary>
    private static IEnumerable<T> Visible<T>(DependencyObject root) where T : FrameworkElement
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T { IsVisible: true } item) yield return item;
            foreach (var descendant in Visible<T>(child)) yield return descendant;
        }
    }

    /// <summary>在 WPF 显示帧中观察实际原生窗口位置，校验显隐期间尺寸和移动方向。</summary>
    private static async Task<int> CheckDockMotion(DockManager manager, Action start, System.Drawing.Rectangle target)
    {
        var source = manager.PhysicalBounds;
        var frames = new List<System.Drawing.Rectangle> { source };
        var done = new TaskCompletionSource();
        void Observe(object? sender, EventArgs args)
        {
            var current = manager.PhysicalBounds;
            if (current != frames[^1]) frames.Add(current);
            if (!manager.IsAnimating) done.TrySetResult();
        }

        start();
        CompositionTarget.Rendering += Observe;
        try
        {
            await done.Task.WaitAsync(TimeSpan.FromSeconds(3));
        }
        finally
        {
            CompositionTarget.Rendering -= Observe;
        }

        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Check(manager.PhysicalBounds == target && frames[^1] == target,
            $"显隐终点错误：预期 {target}，实际 {manager.PhysicalBounds}");
        Check(frames.Count > 2 && frames.All(rect => rect.Size == source.Size &&
            rect.X >= Math.Min(source.X, target.X) && rect.X <= Math.Max(source.X, target.X) &&
            rect.Y >= Math.Min(source.Y, target.Y) && rect.Y <= Math.Max(source.Y, target.Y)),
            "显隐帧位置跳变或尺寸变化");
        for (int i = 1; i < frames.Count; i++)
        {
            Check(Math.Abs(target.X - frames[i].X) <= Math.Abs(target.X - frames[i - 1].X) &&
                  Math.Abs(target.Y - frames[i].Y) <= Math.Abs(target.Y - frames[i - 1].Y),
                "显隐帧发生反向跳变");
        }
        return frames.Count - 1;
    }

    /// <summary>在独立编辑会话中操作已加载的控件，核对对应的数据变化和渲染结果。</summary>
    private static async Task RunCase(string name, AddConfigPanel editor, MainWindow dock)
    {
        var roots = editor.AcceptanceRoots;
        var first = ((RootConfigCard)editor.TreeContainer.Children[0]).Node;
        var original = File.ReadAllText(ConfigPath);
        switch (name)
        {
            case "themes":
                string path = Path.Combine(Output, "appearance.json");
                first.NameTextBox.Text = "未保存的草稿";
                var dark = first.NameTextBox.Background;
                var darkDock = dock.InnerPanel.Parent as Border;
                var surface = darkDock!.Background;
                Capture(editor, "editor-dark");
                Click(editor.ThemeBtn);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Check(ThemeManager.Current == ThemeManager.Light && editor.ThemeGlyph.OpacityMask == editor.FindResource("MoonGlyph") &&
                    first.NameTextBox.Background != dark && darkDock.Background != surface, "编辑器与 Dock 未同步切换");
                Capture(editor, "editor-light");
                Capture(dock, "dock-light");
                Check(JsonDocument.Parse(File.ReadAllText(path)).RootElement.GetProperty("id").GetString() == "light", "偏好未保存");
                ThemeManager.Initialize();
                Check(ThemeManager.Current == ThemeManager.Light && ThemeWarnings == 0, "偏好重新加载失败");
                // 独占偏好文件，使同目录原子替换在 Windows 上真实失败。
                using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    Click(editor.ThemeBtn);
                Check(ThemeWarnings == 1 && ThemeManager.Current == ThemeManager.Light && editor.ThemeGlyph.OpacityMask == editor.FindResource("MoonGlyph"),
                    "写入失败后主题未回滚");
                Click(editor.ThemeBtn);
                Check(ThemeManager.Current == ThemeManager.Dark && roots[0].name == first.NameTextBox.Text &&
                    roots[0].name == "未保存的草稿" && first.IsLoaded, "换色丢失草稿");
                File.WriteAllText(path, "{");
                ThemeManager.Initialize();
                Check(ThemeWarnings == 2 && ThemeManager.Current == ThemeManager.Dark, "异常偏好未回退");
                Click(editor.LanguageBtn);
                Click(editor.LanguageBtn);
                Check(roots[0].name == "未保存的草稿", "切换语言丢失草稿");
                break;

            case "editor":
                Click(first.ExpandBtn);
                Check(!roots[0].IsExpanded && !first.ChildrenContainer.IsVisible, "收起失败");
                Click(first.ExpandBtn);
                Check(first.ChildrenContainer.IsVisible, "展开失败");
                Click(editor.AddRootBtn);
                editor.UpdateLayout();
                Check(roots.Count == 4 && editor.TreeContainer.Children.Count == 4, "新增失败");
                var added = ((RootConfigCard)editor.TreeContainer.Children[3]).Node;
                added.NameTextBox.Text = "Draft";
                Check(roots[3].name == "Draft", "名称未同步草稿");
                Capture(editor, "editor-added");
                Click(added.DeleteBtn);
                Check(roots.Count == 3 && editor.TreeContainer.Children.Count == 3, "删除失败");
                break;

            case "drag":
                var target = (RootConfigCard)editor.TreeContainer.Children[1];
                var pointer = target.TranslatePoint(new Point(10, target.ActualHeight * .75), editor.TreeContainer);
                using (var cancel = new NodeReorderSession(first))
                {
                    Check(!cancel.Update(editor.TreeContainer, pointer, true).IsEmpty, "未命中同级目标");
                    cancel.Update(editor.TreeContainer, pointer, false);
                    cancel.Commit(roots);
                    Check(roots[0] == first.ConfigNode, "取消后顺序改变");
                }
                var child = (SubConfigView)first.ChildrenContainer.Children[0];
                using (var nested = new NodeReorderSession(child))
                    Check(nested.Update(editor.TreeContainer, pointer, true).IsEmpty, "错误命中跨级节点");
                var preview = new NodeDragAdorner(editor.TreeContainer, child.DragRow, child.DragIndent, new Point(child.DragIndent + 8, 14));
                preview.Update(new Point(100, 100), new Rect(editor.TreeContainer.RenderSize), Rect.Empty, true);
                var shift = (TranslateTransform)((DrawingVisual)VisualTreeHelper.GetChild(preview, 0)).Transform;
                Check(shift.X == 92 && shift.Y == 86, "抓取偏移错误");
                using (var move = new NodeReorderSession(first))
                {
                    move.Update(editor.TreeContainer, pointer, true);
                    move.Commit(roots);
                }
                Check(roots[1] == first.ConfigNode && editor.TreeContainer.Children[1] == first.DragContainer, "未复用原卡片排序");
                Check(first.OrdinalText.Text == "02" && child.OrdinalText.Text == "2.1", "排序后层级编号未同步");
                Capture(editor, "drag-reordered");
                break;

            case "dropdown":
                var picker = editor.Picker;
                picker.IsDropDownOpen = true;
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                editor.SearchBox.Text = "Arch";
                var popup = (Popup)picker.Template.FindName("PART_Popup", picker);
                Check(popup.IsOpen && ((ComboBoxItem)picker.Items[0]).Visibility == Visibility.Collapsed &&
                    picker.SelectedIndex == 0, "筛选提前提交或弹层未打开");
                Capture((FrameworkElement)popup.Child, "dropdown-search");
                picker.IsDropDownOpen = false;
                Check(picker.SelectedIndex == 0 && roots.Count == 3, "取消后选择变化");
                picker.IsDropDownOpen = true;
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                picker.SelectedIndex = 1;
                picker.IsDropDownOpen = false;
                Check(editor.AcceptanceRoots.Count == 0 && ConfigManager.Instance.Config.Active.name == "Workspace", "切换方案越过草稿边界");
                break;

            case "profiles":
                var copy = ConfigManager.Instance.CloneConfig(ConfigManager.Instance.Config);
                var manager = new ProfileManagerWindow(copy.profiles, copy.Active) { Owner = editor };
                manager.Show();
                foreach (string operation in new[] { "copy", "rename", "create" })
                {
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    Click(operation == "create" ? manager.Create : Visible<Button>(manager.Rows).First(b => b.Tag as string == operation));
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    var field = Visible<TextBox>(manager.Rows).Single();
                    field.Text = operation;
                    Capture(manager, "profiles-" + operation);
                    Click(Visible<Button>(manager.Rows).Single(b => Equals(b.ToolTip, manager.Resources["Done"])));
                    Check(copy.profiles.Any(p => p.name == operation), "方案操作失败：" + operation);
                }
                Check(copy.profiles.Count == 4 && copy.profiles[2].buttons[0].id != copy.profiles[0].buttons[0].id, "复制未分配新标识");
                manager.Close();
                break;

            case "details":
                var node = roots[2];
                foreach (bool save in new[] { false, true })
                {
                    var detail = new NodeDetailWindow { Owner = editor };
                    detail.Init(node);
                    var edit = detail.Dispatcher.InvokeAsync(() =>
                    {
                        detail.PathBox.Text = Output;
                        detail.EnablePlacementCheckBox.IsChecked = true;
                        detail.CornerBox.SelectedIndex = 0;
                        detail.WidthBox.Text = "640";
                        detail.HeightBox.Text = "480";
                        Capture(detail, save ? "details-confirm" : "details-cancel");
                        Click(save ? detail.ConfirmBtn : detail.CancelBtn);
                    }, DispatcherPriority.ApplicationIdle);
                    var result = detail.ShowDialog();
                    await edit;
                    Check(result == save && node.arg.path == (save ? Output : "") &&
                        node.arg.windowWidth == (save ? 640 : 0), "参数确认或取消错误");
                }
                break;

            case "dock":
            {
                foreach (var edge in Enum.GetValues<DockEdge>())
                {
                    if (ScreenHelper.IsEdgeConnected(DockState.CurrentScreenIndex, edge))
                    {
                        int screen = Enumerable.Range(0, System.Windows.Forms.Screen.AllScreens.Length)
                            .FirstOrDefault(index => !ScreenHelper.IsEdgeConnected(index, edge), -1);
                        Check(screen >= 0, "没有可用外边缘：" + edge);
                        DockState.SetScreenIndex(screen);
                        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                        dock = (MainWindow)System.Windows.Application.Current.MainWindow;
                    }
                    DockState.SetEdge(edge);
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    Check(DockState.CurrentEdge == edge && dock.InnerPanel.Orientation == ScreenHelper.getMainLayoutOrientation(edge),
                        "停靠方向不符：" + edge);
                    var tiles = Visible<IconButton>(dock).ToList();
                    Check(tiles.Count == 3 && tiles.All(t => t.IconImage.Source != null), "Dock 图标加载失败");
                    var saved = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(ConfigPath))!.dockPlacement;
                    Check(saved == DockState.Model.placement && (saved == null || saved.autoCenter == true),
                        "换边或换屏未保存自动居中位置");
                    Check(dock.Chrome.Handles.All(handle => handle.IsVisible && handle.ActualWidth > 0 && handle.ActualHeight > 0),
                        "双端手柄不可见");
                    Capture(dock, "dock-" + edge);
                    var motionManager = dock.AcceptanceDockManager;
                    var shownBounds = motionManager.PhysicalBounds;
                    var hiddenBounds = shownBounds;
                    hiddenBounds.Offset(edge switch
                    {
                        DockEdge.Left => -shownBounds.Width,
                        DockEdge.Right => shownBounds.Width,
                        _ => 0
                    }, edge switch
                    {
                        DockEdge.Top => -shownBounds.Height,
                        DockEdge.Bottom => shownBounds.Height,
                        _ => 0
                    });
                    int hideFrames = await CheckDockMotion(motionManager, motionManager.HideDock, hiddenBounds);
                    int showFrames = await CheckDockMotion(motionManager, motionManager.ShowDock, shownBounds);
                    Notes.Add($"{edge} 显隐实际位置变化帧数：滑出 {hideFrames}，滑入 {showFrames}");
                    // 在两个实际手柄上派发菜单入口，核对可用边与停靠状态。
                    foreach (var handle in dock.Chrome.Handles)
                    {
                        Click(handle);
                        var menu = dock.AcceptanceMenu!;
                        Check(menu?.IsOpen == true, "手柄菜单未打开");
                        var edges = menu!.Items.OfType<System.Windows.Controls.MenuItem>().Take(4).ToArray();
                        Check(edges.Length == 4 && edges[(int)edge].IsChecked &&
                            Enum.GetValues<DockEdge>().All(candidate => edges[(int)candidate].IsEnabled !=
                                ScreenHelper.IsEdgeConnected(DockState.CurrentScreenIndex, candidate)), "手柄菜单边缘状态错误");
                        Capture(menu, $"dock-menu-{edge}-{handle.Name}");
                        var closed = new TaskCompletionSource();
                        menu.Closed += (_, _) => closed.TrySetResult();
                        menu.IsOpen = false;
                        await closed.Task.WaitAsync(TimeSpan.FromSeconds(2));
                    }
                    Notes.Add($"{edge}：屏幕 {DockState.CurrentScreenIndex}，DPI {VisualTreeHelper.GetDpi(dock).PixelsPerInchX}");
                }
                var configManager = ConfigManager.Instance;
                var screenNow = ScreenHelper.GetScreen(DockState.CurrentScreenIndex);
                var edgeNow = DockState.CurrentEdge;
                var layoutNow = DockLayout.Calculate(screenNow, edgeNow, configManager.Config.Active.buttons.Count);
                var emptyLayout = DockLayout.Calculate(screenNow, edgeNow, 0);
                var fullLayout = DockLayout.Calculate(screenNow, edgeNow, int.MaxValue);
                Check(emptyLayout.Count == 0 && fullLayout.Count == fullLayout.Capacity &&
                      fullLayout.LengthDip <= fullLayout.SpanDip * 0.9 + 0.01,
                      "空方案或满容量布局错误");

                // 旧记录缺少居中字段时使用手动偏移，空记录则保持默认居中。
                var legacy = JsonSerializer.Deserialize<DockPlacement>(
                    JsonSerializer.Serialize(new { device = screenNow.DeviceName, edge = edgeNow, offsetDip = 20d }))!;
                Check(legacy.autoCenter == false && legacy.offsetDip == 20, "旧位置记录兼容失败");
                var stale = configManager.CloneConfig(configManager.Config);
                stale.dockPlacement = null;
                Check(configManager.CloneConfig(stale).dockPlacement == null, "空记录规范化失败");
                stale.dockPlacement = legacy with { autoCenter = null };
                Check(configManager.CloneConfig(stale).dockPlacement?.autoCenter == false, "空居中字段兼容失败");

                // 原始编辑器仍持有草稿；位置写入失败时磁盘不变，恢复后可重试。
                first.NameTextBox.Text = "停靠验证草稿";
                string beforePosition = File.ReadAllText(ConfigPath);
                using (File.Open(ConfigPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    Check(DockState.Commit(legacy), "有效手动位置被拒绝");
                    Check(DockState.PlacementSavePending && DockState.Model.placement == legacy &&
                          File.ReadAllText(ConfigPath) == beforePosition, "保存失败后会话位置或磁盘状态错误");
                }
                DockState.RetrySave();
                Check(!DockState.PlacementSavePending && configManager.Config.dockPlacement == legacy &&
                      first.NameTextBox.Text == "停靠验证草稿", "位置重试或草稿隔离失败");
                Check(configManager.UpdateAndSave(stale) && configManager.Config.dockPlacement == legacy,
                      "编辑器旧快照覆盖了最新停靠位置");
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Notes.Add("旧记录与空值、容量、写入失败后会话保留和重试、过期快照位置隔离通过");

                // 使用实际显示器几何进行候选算法检查，不将其标为物理输入验收。
                var origin = layoutNow.GetRectangle(null);
                var dockPointer = new System.Drawing.Point(origin.Left + origin.Width / 2, origin.Top + origin.Height / 2);
                var session = new DockDragSession(screenNow, layoutNow, origin, dockPointer);
                var boundsNow = screenNow.Bounds;
                var edgePoint = edgeNow switch
                {
                    DockEdge.Top => new System.Drawing.Point(dockPointer.X, boundsNow.Top + 2),
                    DockEdge.Bottom => new System.Drawing.Point(dockPointer.X, boundsNow.Bottom - 2),
                    DockEdge.Left => new System.Drawing.Point(boundsNow.Left + 2, dockPointer.Y),
                    _ => new System.Drawing.Point(boundsNow.Right - 2, dockPointer.Y)
                };
                var frame = session.Update(edgePoint, configManager.Config.Active.buttons.Count);
                Check(frame.Placement?.edge == edgeNow && frame.Placement.autoCenter == true &&
                      frame.Rectangle == layoutNow.GetRectangle(null), "原边居中候选与正式布局不一致");
                var free = session.Update(new System.Drawing.Point(boundsNow.Left + boundsNow.Width / 2,
                    boundsNow.Top + boundsNow.Height / 2), configManager.Config.Active.buttons.Count);
                Check(free.Placement == null, "屏幕中央仍存在吸附候选");
                DockPreviewWindow[] previewLayers;
                using (var dockPreview = new DockDragPreview())
                {
                    dockPreview.Render(frame, configManager.Config.Active.buttons);
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    // 原生宿主直接显示，等待 100ms 提示淡入结束后检查稳定画面。
                    await Task.Delay(150);
                    previewLayers = dockPreview.AcceptanceLayers;
                    Check(previewLayers.Length == 2 && previewLayers.All(layer =>
                        layer.AcceptanceHandle != IntPtr.Zero && layer.AcceptanceVisible &&
                        !layer.AcceptanceVisual.IsHitTestVisible && !layer.AcceptanceVisual.Focusable),
                        "预览宿主不可见或存在焦点及命中风险");
                    var mirror = previewLayers.Single(layer => layer.AcceptanceVisual is Grid).AcceptanceVisual;
                    var mirrorDpi = VisualTreeHelper.GetDpi(mirror);
                    Check(Math.Abs(mirror.ActualWidth * mirrorDpi.DpiScaleX - frame.Rectangle.Width) <= 1 &&
                        Math.Abs(mirror.ActualHeight * mirrorDpi.DpiScaleY - frame.Rectangle.Height) <= 1,
                        "首次预览发生 DPI 重复缩放");
                    foreach (var layer in previewLayers)
                        Capture(layer.AcceptanceVisual, layer.AcceptanceVisual is Canvas ? "dock-preview-guides" : "dock-preview-snap");
                    dockPreview.Render(free, configManager.Config.Active.buttons);
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    Capture(mirror, "dock-preview-free");

                    // 反复更新候选后立即释放，校验尚未执行的 DPI 回调不访问已经关闭的 HWND。
                    int other = Enumerable.Range(0, System.Windows.Forms.Screen.AllScreens.Length)
                        .FirstOrDefault(index => index != DockState.CurrentScreenIndex &&
                            DockState.TryGetAvailableEdge(index, edgeNow, out _), -1);
                    if (other >= 0 && DockState.TryGetAvailableEdge(other, edgeNow, out var otherEdge))
                    {
                        var screenOther = ScreenHelper.GetScreen(other);
                        var otherLayout = DockLayout.Calculate(screenOther, otherEdge, configManager.Config.Active.buttons.Count);
                        var otherPlacement = new DockPlacement(screenOther.DeviceName, otherEdge, otherLayout.CenterOffsetDip, true);
                        var available = Enum.GetValues<DockEdge>().Where(candidate =>
                            !ScreenHelper.IsEdgeConnected(other, candidate)).ToArray();
                        dockPreview.Render(new DockDragFrame(screenOther, available, otherPlacement,
                            otherLayout, otherLayout.GetRectangle(null)), configManager.Config.Active.buttons);
                        dockPreview.Render(frame, configManager.Config.Active.buttons);
                    }
                    dockPreview.Dispose();
                }
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Check(previewLayers.All(layer => layer.AcceptanceHandle == IntPtr.Zero && !layer.AcceptanceVisible),
                    "预览窗口未清理");
                Notes.Add("候选居中、自由镜像及预览窗口渲染与清理通过");
                break;
            }

            case "layout":
                foreach (string culture in LocalizationHelper.SupportedCultures)
                {
                    LocalizationHelper.ApplyCulture(culture);
                    var layout = new AddConfigPanel();
                    layout.Init();
                    layout.Show();
                    foreach (bool small in new[] { true, false })
                    {
                        layout.Width = small ? layout.MinWidth : 980;
                        layout.Height = small ? layout.MinHeight : 720;
                        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                        Capture(layout, $"layout-{culture}-{layout.Width}");
                        var card = (RootConfigCard)layout.TreeContainer.Children[0];
                        Check(card.Node.OrdinalText.Text == "01" &&
                            Visible<TextBlock>(card.Node.TypeComboBox).Any(t => t.Text == LocalizationHelper.GetLocalizedString(ExConfigType.Combine)),
                            "根节点标题或功能未本地化：" + culture);
                        foreach (var entry in new FrameworkElement[] { layout.TitleText, layout.ThemeBtn, layout.LanguageBtn, layout.CloseBtn, layout.ConfirmBtn })
                        {
                            var pos = entry.TranslatePoint(new Point(), layout);
                            Check(pos.X >= 0 && pos.Y >= 0 && pos.X + entry.ActualWidth <= layout.ActualWidth + 1 &&
                                pos.Y + entry.ActualHeight <= layout.ActualHeight + 1, "控件越界：" + entry.Name);
                        }
                    }
                    layout.Close();
                }
                break;
        }
        if (name == "dock")
        {
            // 停靠操作允许更新全局位置，其余配置和编辑草稿仍须隔离。
            var before = JsonNode.Parse(original)!.AsObject();
            var after = JsonNode.Parse(File.ReadAllText(ConfigPath))!.AsObject();
            before.Remove("dockPlacement");
            after.Remove("dockPlacement");
            Check(JsonNode.DeepEquals(before, after), "停靠操作意外写入方案配置");
        }
        else Check(File.ReadAllText(ConfigPath) == original, "场景意外写入按钮配置");
    }
}
#endif
