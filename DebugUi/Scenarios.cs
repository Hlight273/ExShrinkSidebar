#if DEBUG
using ExShrinkSidebar.Script.Core;
using ExShrinkSidebar.Script.Localization;
using ExShrinkSidebar.Script.Model;
using ExShrinkSidebar.Script.Utils;
using ExShrinkSidebar.UI.Views.EditConfigView;
using ExShrinkSidebar.UI.Views.MainWindow;
using System.IO;
using System.Text.Json;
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
                Check(ThemeManager.Current == ThemeManager.Light && editor.ThemeGlyph.Data == editor.FindResource("MoonGlyph") &&
                    first.NameTextBox.Background != dark && darkDock.Background != surface, "编辑器与 Dock 未同步切换");
                Capture(editor, "editor-light");
                Capture(dock, "dock-light");
                Check(JsonDocument.Parse(File.ReadAllText(path)).RootElement.GetProperty("id").GetString() == "light", "偏好未保存");
                ThemeManager.Initialize();
                Check(ThemeManager.Current == ThemeManager.Light && ThemeWarnings == 0, "偏好重新加载失败");
                // 独占偏好文件，使同目录原子替换在 Windows 上真实失败。
                using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    Click(editor.ThemeBtn);
                Check(ThemeWarnings == 1 && ThemeManager.Current == ThemeManager.Light && editor.ThemeGlyph.Data == editor.FindResource("MoonGlyph"),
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
                    Capture(dock, "dock-" + edge);
                    Notes.Add($"{edge}：屏幕 {DockState.CurrentScreenIndex}，DPI {VisualTreeHelper.GetDpi(dock).PixelsPerInchX}");
                }
                break;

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
        Check(File.ReadAllText(ConfigPath) == original, "场景意外写入按钮配置");
    }
}
#endif
