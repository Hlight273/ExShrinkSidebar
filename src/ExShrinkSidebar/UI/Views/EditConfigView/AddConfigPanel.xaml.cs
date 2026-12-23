using ExShrinkSidebar.Services;
using ExShrinkSidebar.Core.Events;
using ExShrinkSidebar.Localization;
using ExShrinkSidebar.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Documents;
using System.Windows.Media;

namespace ExShrinkSidebar.UI.Views.EditConfigView
{
    public partial class AddConfigPanel : Window
    {
        private AppConfig _workingConfig = new AppConfig();
        // 记录草稿创建时的磁盘版本，关闭确认与直接保存使用同一冲突检查。
        private long _draftRevision;
        private List<ButtonConfig> _rootList = new List<ButtonConfig>();
#if DEBUG
        // 验收直接核对排序会话实际修改的草稿，避免对复制列表做无效断言。
        internal List<ButtonConfig> AcceptanceRoots => _rootList;
#endif
        private NodeDragAdorner? _dragAdorner;
        private ButtonConfig? _dragNode;
        private SubConfigView? _dropTarget;
        private NodeReorderSession? _reorderSession;
        // 自动滚动的边缘触发距离，单位为 WPF 设备无关像素。
        private const double DragScrollEdgeSize = 48;
        // 指针贴近边缘时的最大滚动速度，单位为设备无关像素/秒。
        private const double DragScrollMaxSpeed = 600;
        // 以约每秒 60 次的频率更新滚动，静止指针也能持续触发。
        private readonly DispatcherTimer _dragScrollTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(16)
        };

        public AddConfigPanel()
        {
            InitializeComponent();
            RefreshThemeButton();
            _dragScrollTimer.Tick += OnDragScrollTick;
            EVENT.on<ConfigNodeEventArg>(EventIds.ON_CONFIG_NODE_DELETE_REQUEST, OnNodeDeleteRequest);
            EVENT.on<LanguageChangedEventArg>(EventIds.ON_LANGUAGE_CHANGED, OnLanguageChanged);
        }

        /// <summary>打开全部方案的独立工作副本。</summary>
        public void Init()
        {
            LanguageBtn.Content = UiTextCatalog.Get("Ui_SwitchLanguage");
            TitleText.Text = UiTextCatalog.Get(UiTextCatalog.ConfigEditorTitle);
            AddRootBtn.ToolTip = UiTextCatalog.Get(UiTextCatalog.AddRootTooltip);
            AddLabel.Text = UiTextCatalog.Get(UiTextCatalog.AddRootTooltip);
            ConfirmBtn.Content = UiTextCatalog.Get(UiTextCatalog.ProfileSave);
            _draftRevision = ConfigManager.Instance.ExternalRevision;
            _workingConfig = ConfigManager.Instance.CloneConfig(ConfigManager.Instance.Config);
            _rootList = _workingConfig.Active.buttons;
            EVENT.on<ConfigNodeEventArg>(EventIds.ON_CONFIG_NODE_UPDATED, OnNodeChanged);
            RenderTree();
        }

        private void CreateNewConfig()
        {
            var newCfg = new ButtonConfig
            {
                id = ConfigManager.Instance.ReserveNextId(),
                name = UiTextCatalog.Get(UiTextCatalog.NewConfigName),
                configType = ExConfigType.Execute
            };

            _rootList.Add(newCfg);
        }

        /// <summary>重建工作副本的根视图，保留方案和节点标识。</summary>
        private void RenderTree()
        {
            RefreshProfileBar();
            _highlight = null;
            TreeContainer.Children.Clear();
            if (_rootList == null)
            {
                return;
            }

            foreach (var cfg in _rootList)
            {
                TreeContainer.Children.Add(new RootConfigCard(cfg, TreeContainer.Children.Count + 1));
            }
        }

        /// <summary>从 Dock 打开同一份草稿；目标变动时不覆盖未提交的编辑。</summary>
        internal void EditDesktopLayout(ButtonConfig source,DesktopLayoutManager.Session? capture)
        {
            var root=_rootList.FirstOrDefault(n=>n.id==source.id && n.configType==source.configType);
            if(root==null)
            {
                System.Windows.MessageBox.Show(this,UiTextCatalog.Get("WsChanged"));
                return;
            }
            var layout=new LayoutWindow(root){Owner=this};
            try
            {
                if(capture!=null) foreach(var (id,slot) in capture.Slots)
                {
                    if(!slot.Window.Verified) continue;
                    var node=layout.Draft.Items.Keys.FirstOrDefault(n=>n.Id==id);
                    if(node==null || node!=slot.Step)
                        throw new InvalidOperationException(UiTextCatalog.Get("WsChanged"));
                    layout.Draft.Items[node]=slot.Window.Capture(layout.Draft.Items[node].Relative);
                }
                if(layout.ShowDialog()==true){layout.Draft.Apply(root);RenderTree();}
            }
            catch(Exception ex){System.Windows.MessageBox.Show(this,ex.Message);}
        }

        private void OnNodeDeleteRequest(object? sender, ConfigNodeEventArg e)
        {
            var nodeToDelete = e.Data;
            if (nodeToDelete == null)
            {
                return;
            }

            if (nodeToDelete.Parent == null)
            {
                _rootList.Remove(nodeToDelete);
            }
            else
            {
                nodeToDelete.Parent.logicChain.Remove(nodeToDelete);
            }

            RenderTree();
        }

        /// <summary>桌面捕获只追加草稿，后续仍需编辑器保存。</summary>
        private void CreateDesktopLayout(object sender,RoutedEventArgs e)
        {
            var picker=new DesktopPicker {Owner=this};
            if(picker.ShowDialog()!=true) return;
            var root=new ButtonConfig { id=ConfigManager.Instance.ReserveNextId(),name=UiTextCatalog.Get("WsLayout"),
                configType=ExConfigType.DesktopLayout,desktopLayout=new(){Windows=picker.Result} };
            var layout=new LayoutWindow(root){Owner=this};
            if(layout.ShowDialog()!=true) return;
            layout.Draft.Apply(root);
            _rootList.Add(root);
            RenderTree();
            TreeScrollViewer.ScrollToEnd();
        }

        private void OnAddRootClick(object sender, RoutedEventArgs e)
        {
            CreateNewConfig();
            RenderTree();
        }

        /// <summary>
        /// 在编辑器内运行节点拖拽，并确保松手、取消或异常时释放自动滚动状态。
        /// </summary>
        internal void DragNode(SubConfigView source, ButtonConfig node, System.Windows.Point grabOffset)
        {
            var layer = AdornerLayer.GetAdornerLayer(TreeScrollViewer);
            var sourceContainer = source.DragContainer;
            var previousOpacity = sourceContainer.Opacity;
            try
            {
                _dragNode = node;
                if (layer != null)
                {
                    _dragAdorner = new NodeDragAdorner(TreeScrollViewer, source.DragRow, source.DragIndent, grabOffset);
                    layer.Add(_dragAdorner);
                }
                // 仅隐藏视觉内容，保留占位，避免拖动开始时其他节点突然跳位。
                _reorderSession = new NodeReorderSession(source);
                sourceContainer.Opacity = 0;
                UpdateDragFeedback();
                source.GiveFeedback += OnNodeGiveFeedback;
                CompositionTarget.Rendering += OnDragRendering;
                _dragScrollTimer.Start();
                System.Windows.DragDrop.DoDragDrop(source,
                    new System.Windows.DataObject(typeof(ButtonConfig), node),
                    System.Windows.DragDropEffects.Move);
            }
            finally
            {
                _dragScrollTimer.Stop();
                _reorderSession?.Dispose();
                _reorderSession = null;
                CompositionTarget.Rendering -= OnDragRendering;
                source.GiveFeedback -= OnNodeGiveFeedback;
                if (_dragAdorner != null)
                {
                    layer?.Remove(_dragAdorner);
                }
                _dragAdorner = null;
                _dragNode = null;
                _dropTarget = null;
                sourceContainer.Opacity = previousOpacity;
            }
        }

        /// <summary>以普通指针配合节点预览，保留无效落点的禁止光标。</summary>
        private void OnNodeGiveFeedback(object sender, System.Windows.GiveFeedbackEventArgs e)
        {
            e.UseDefaultCursors = false;
            System.Windows.Input.Mouse.SetCursor(e.Effects == System.Windows.DragDropEffects.Move
                ? System.Windows.Input.Cursors.Arrow : System.Windows.Input.Cursors.No);
            e.Handled = true;
        }

        /// <summary>随渲染帧更新预览，并重新命中滚动后的节点。</summary>
        private void OnDragRendering(object? sender, EventArgs e)
        {
            UpdateDragFeedback();
        }

        /// <summary>
        /// 统一计算预览、插入提示与松手落点，防止滚动后提示和提交目标不一致。
        /// </summary>
        private void UpdateDragFeedback()
        {
            _dropTarget = null;
            if (_dragNode == null || !IsVisible ||
                TreeScrollViewer.Template.FindName("PART_ScrollContentPresenter", TreeScrollViewer)
                    is not ScrollContentPresenter viewport)
            {
                return;
            }

            var cursor = System.Windows.Forms.Cursor.Position;
            var pointer = TreeScrollViewer.PointFromScreen(new System.Windows.Point(cursor.X, cursor.Y));
            var viewportOrigin = viewport.TranslatePoint(new System.Windows.Point(), TreeScrollViewer);
            var viewportBounds = new Rect(viewportOrigin, viewport.RenderSize);
            var visible = viewportBounds.Contains(pointer);
            // 即时计算目标描边；拖拽期间不计时、不改变其他节点位置。
            var targetBounds = _reorderSession?.Update(TreeScrollViewer, pointer, visible) ?? Rect.Empty;
            _dropTarget = _reorderSession?.Target;
            _dragAdorner?.Update(pointer, viewportBounds, targetBounds, visible);
        }

        /// <summary>仅接受本编辑器正在拖动的节点，并以统一命中结果反馈可放置状态。</summary>
        private void TreeScrollViewer_PreviewDragOver(object sender, System.Windows.DragEventArgs e)
        {
            UpdateDragFeedback();
            e.Effects = _dropTarget != null && _dragNode != null &&
                ReferenceEquals(e.Data.GetData(typeof(ButtonConfig)), _dragNode)
                ? System.Windows.DragDropEffects.Move : System.Windows.DragDropEffects.None;
            e.Handled = true;
        }

        /// <summary>松手时重新核对落点，只提交一次同级排序。</summary>
        private void TreeScrollViewer_PreviewDrop(object sender, System.Windows.DragEventArgs e)
        {
            UpdateDragFeedback();
            e.Handled = true;
            e.Effects = System.Windows.DragDropEffects.None;
            if (_dropTarget == null || _dragNode == null ||
                !ReferenceEquals(e.Data.GetData(typeof(ButtonConfig)), _dragNode))
            {
                return;
            }
            e.Effects = System.Windows.DragDropEffects.Move;
            _reorderSession?.Commit(_dragNode.Parent == null ? _rootList : _dragNode.Parent.logicChain);
            RefreshProfileBar();
        }

        /// <summary>
        /// 根据当前屏幕指针位置在内容视口边缘持续滚动，不依赖鼠标移动事件。
        /// </summary>
        private void OnDragScrollTick(object? sender, EventArgs e)
        {
            if (!IsVisible || (System.Windows.Forms.Control.MouseButtons & System.Windows.Forms.MouseButtons.Left) == 0)
            {
                _dragScrollTimer.Stop();
                return;
            }

            // 使用内容视口排除滚动条、标题栏和底部按钮；屏幕坐标转换同时处理 DPI。
            if (TreeScrollViewer.Template.FindName("PART_ScrollContentPresenter", TreeScrollViewer)
                is not ScrollContentPresenter viewport || viewport.ActualHeight <= 0)
            {
                return;
            }

            // OLE 拖拽循环中 WPF 鼠标位置可能不更新，因此读取系统指针位置。
            var cursor = System.Windows.Forms.Cursor.Position;
            var position = viewport.PointFromScreen(new System.Windows.Point(cursor.X, cursor.Y));
            if (position.X < 0 || position.X >= viewport.ActualWidth ||
                position.Y < 0 || position.Y >= viewport.ActualHeight)
            {
                return;
            }

            var edgeSize = Math.Min(DragScrollEdgeSize, viewport.ActualHeight / 2);
            double directionAndSpeed = 0;
            if (position.Y < edgeSize)
            {
                directionAndSpeed = -(1 - position.Y / edgeSize);
            }
            else if (position.Y > viewport.ActualHeight - edgeSize)
            {
                directionAndSpeed = 1 - (viewport.ActualHeight - position.Y) / edgeSize;
            }

            if (directionAndSpeed != 0)
            {
                // 限制到有效偏移范围，避免抵达首尾后继续请求越界滚动。
                var offset = TreeScrollViewer.VerticalOffset +
                    directionAndSpeed * DragScrollMaxSpeed * _dragScrollTimer.Interval.TotalSeconds;
                TreeScrollViewer.ScrollToVerticalOffset(Math.Clamp(offset, 0, TreeScrollViewer.ScrollableHeight));
            }
        }

        private void OnConfirmClick(object sender, RoutedEventArgs e)
        {
            if (ConfigManager.Instance.UpdateAndSave(_workingConfig, draftRevision: _draftRevision))
            {
                RefreshProfileBar();
                Notice.Text = UiTextCatalog.Get(UiTextCatalog.ProfileSaved);
            }
        }

        /// <summary>以实际生效的主题恢复选中项，写入失败不触碰配置草稿。</summary>
        private void OnThemeClick(object sender, RoutedEventArgs e)
        {
            ThemeManager.Switch(ThemeManager.Current == ThemeManager.Dark ? ThemeManager.Light : ThemeManager.Dark);
            RefreshThemeButton();
        }

        private void OnDragMove(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                DragMove();
            }
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void ResizeTopLeft_DragDelta(object sender, DragDeltaEventArgs e)
        {
            ResizeFromTop(e.VerticalChange);
            ResizeFromLeft(e.HorizontalChange);
        }

        private void ResizeTopRight_DragDelta(object sender, DragDeltaEventArgs e)
        {
            ResizeFromTop(e.VerticalChange);
            ResizeFromRight(e.HorizontalChange);
        }

        private void ResizeBottomLeft_DragDelta(object sender, DragDeltaEventArgs e)
        {
            ResizeFromBottom(e.VerticalChange);
            ResizeFromLeft(e.HorizontalChange);
        }

        private void ResizeBottomRight_DragDelta(object sender, DragDeltaEventArgs e)
        {
            ResizeFromBottom(e.VerticalChange);
            ResizeFromRight(e.HorizontalChange);
        }

        private void ResizeFromLeft(double horizontalChange)
        {
            var updatedWidth = Math.Max(MinWidth, Width - horizontalChange);
            var delta = Width - updatedWidth;
            Width = updatedWidth;
            Left += delta;
        }

        private void ResizeFromRight(double horizontalChange)
        {
            Width = Math.Max(MinWidth, Width + horizontalChange);
        }

        private void ResizeFromTop(double verticalChange)
        {
            var updatedHeight = Math.Max(MinHeight, Height - verticalChange);
            var delta = Height - updatedHeight;
            Height = updatedHeight;
            Top += delta;
        }

        private void ResizeFromBottom(double verticalChange)
        {
            Height = Math.Max(MinHeight, Height + verticalChange);
        }

        /// <summary>显示目标主题，切换失败时仍以实际已生效的主题为准。</summary>
        private void RefreshThemeButton()
        {
            bool dark = ThemeManager.Current == ThemeManager.Dark;
            ThemeGlyph.SetResourceReference(System.Windows.UIElement.OpacityMaskProperty, dark ? "SunGlyph" : "MoonGlyph");
            ThemeBtn.ToolTip = UiTextCatalog.Get(dark ? "Ui_ThemeLight" : "Ui_ThemeDark");
        }

        /// <summary>切换应用语言，沿用托盘的通知和草稿刷新路径。</summary>
        private void OnLanguageClick(object sender, RoutedEventArgs e)
        {
            ((App)System.Windows.Application.Current).ChangeLanguage(
                System.Globalization.CultureInfo.CurrentUICulture.Name == "en-US" ? "zh-CN" : "en-US");
        }

        private void OnLanguageChanged(object? sender, LanguageChangedEventArg e)
        {
            RefreshThemeButton();
            LanguageBtn.Content = UiTextCatalog.Get("Ui_SwitchLanguage");
            TitleText.Text = UiTextCatalog.Get(UiTextCatalog.ConfigEditorTitle);
            AddRootBtn.ToolTip = UiTextCatalog.Get(UiTextCatalog.AddRootTooltip);
            AddLabel.Text = UiTextCatalog.Get(UiTextCatalog.AddRootTooltip);
            ConfirmBtn.Content = UiTextCatalog.Get(UiTextCatalog.ProfileSave);
            CloseBtn.ToolTip = Asset.Properties.StringResources.Ui_CloseEditor;
            RenderTree();
        }

        protected override void OnClosed(EventArgs e)
        {
            _dragScrollTimer.Stop();
            _dragScrollTimer.Tick -= OnDragScrollTick;
            _reorderSession?.Dispose();
            _reorderSession = null;
            CompositionTarget.Rendering -= OnDragRendering;
            if (_dragAdorner != null)
            {
                AdornerLayer.GetAdornerLayer(TreeScrollViewer)?.Remove(_dragAdorner);
                _dragAdorner = null;
            }
            base.OnClosed(e);
            EVENT.off<ConfigNodeEventArg>(EventIds.ON_CONFIG_NODE_UPDATED, OnNodeChanged);
            EVENT.off<ConfigNodeEventArg>(EventIds.ON_CONFIG_NODE_DELETE_REQUEST, OnNodeDeleteRequest);
            EVENT.off<LanguageChangedEventArg>(EventIds.ON_LANGUAGE_CHANGED, OnLanguageChanged);
        }
    }
}
