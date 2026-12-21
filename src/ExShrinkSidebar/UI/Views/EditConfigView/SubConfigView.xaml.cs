using ExShrinkSidebar.Resources;
using ExShrinkSidebar.Services;
using ExShrinkSidebar.Core.Events;
using ExShrinkSidebar.Localization;
using ExShrinkSidebar.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Point = System.Windows.Point;

namespace ExShrinkSidebar.UI.Views.EditConfigView
{
    public partial class SubConfigView : System.Windows.Controls.UserControl
    {
        private ButtonConfig? _cfg;
        private int _depth;
        private string _prefix = "";
        private string _path = "";
        private bool _isBinding;
        private Point _dragStartPoint;
        private Point _dragGrabOffset;
        private bool _canStartDrag;
        // 每一层配置树在节点行内增加的缩进，单位为设备无关像素。
        private const int INDENT_WIDTH = 20;

        /// <summary>提供当前节点数据，供编辑器校验同级落点。</summary>
        internal ButtonConfig ConfigNode => _cfg ?? throw new InvalidOperationException("节点尚未绑定配置。");

        /// <summary>提供自身节点行，不包含展开的子树。</summary>
        internal FrameworkElement DragRow => NodeBorder;

        /// <summary>根节点使用完整外层卡片，子节点使用包含展开子树的视图作为提示边界。</summary>
        internal FrameworkElement DragContainer => ConfigNode.Parent == null &&
            Parent is StackPanel content && content.Parent is Border card ? card : this;

        /// <summary>节点的树层级缩进，用于对齐快照及插入提示。</summary>
        internal double DragIndent => _depth * INDENT_WIDTH;

        /// <summary>排序复用控件，父路径改变时同步刷新已有子树，不重建输入框。</summary>
        internal int SiblingOrdinal
        {
            set
            {
                _path = _prefix + value;
                OrdinalText.Text = _depth == 0 ? value.ToString("D2") : _path;
                for (int i = 0; i < ChildrenContainer.Children.Count; i++)
                {
                    var child = (SubConfigView)ChildrenContainer.Children[i];
                    child._prefix = _path + ".";
                    child.SiblingOrdinal = i + 1;
                }
            }
        }

        public SubConfigView()
        {
            InitializeComponent();
            Loaded += (_, _) =>
            {
                if (_cfg != null && Window.GetWindow(this) is AddConfigPanel editor)
                    editor.SelectNode(_cfg, NodeBorder, true);
            };
            NodeBorder.PreviewMouseDown += (_, _) =>
            {
                if (_cfg != null && Window.GetWindow(this) is AddConfigPanel editor)
                    editor.SelectNode(_cfg, NodeBorder, false);
            };
            NodeBorder.MouseRightButtonUp += (_, e) =>
            {
                if (_cfg == null || Window.GetWindow(this) is not AddConfigPanel editor) return;
                editor.OpenCopyMenu(_cfg, NodeBorder);
                e.Handled = true;
            };
            TypeComboBox.SelectedValuePath = "Key";
            System.Windows.Automation.AutomationProperties.SetName(NameTextBox, UiTextCatalog.Get(UiTextCatalog.ConfigNameLabel));
            System.Windows.Automation.AutomationProperties.SetName(TypeComboBox, UiTextCatalog.Get(UiTextCatalog.FunctionLabel));
        }

        /// <summary>绑定工作副本节点、树层级、父节点和从 1 开始的同级显示序号。</summary>
        public void SetData(ButtonConfig cfg, int depth = 0, ButtonConfig? parent = null, int siblingOrdinal = 1)
        {
            _isBinding = true;
            _cfg = cfg;
            _depth = depth;
            _cfg.Parent = parent;
            if (depth == 0)
            {
                OrdinalBadge.SetResourceReference(Border.BackgroundProperty, "Brush.Node.OrdinalSurface");
                OrdinalText.SetResourceReference(ForegroundProperty, "Brush.Accent");
                OrdinalText.SetResourceReference(FontWeightProperty, "FontWeight.Heading");
            }
            SiblingOrdinal = siblingOrdinal;

            IndentPad.Width = depth * INDENT_WIDTH;
            ChildDragHandle.ToolTip = UiTextCatalog.Get(UiTextCatalog.DragToReorder);
            TypeComboBox.ItemsSource = Enum.GetValues<ExConfigType>()
                .Where(type => depth == 0 || type != ExConfigType.DesktopLayout)
                .Select(type => new
                {
                    Key = type,
                    Value = LocalizationHelper.GetLocalizedString(type),
                    IconPath = type == ExConfigType.DesktopLayout ? FindResource("Layout.ActionIcon") : ResHelper.GetExConfigTypeIconPath(type)
                }).ToArray();
            TypeComboBox.SelectedValue = cfg.configType;
            NameTextBox.Text = cfg.name ?? string.Empty;

            RefreshNodeDisplay();
            RenderChildren();
            _isBinding = false;
        }

        private void RefreshNodeDisplay()
        {
            if (_cfg == null) return;
            var summary = BuildSummary();
            NameTextBox.ToolTip = summary;
            bool group = _cfg.useChainLogic || _cfg.configType == ExConfigType.DesktopLayout;
            bool missing = _cfg.configType is ExConfigType.OpenFolder or ExConfigType.Execute &&
                           string.IsNullOrWhiteSpace(_cfg.arg?.path);
            StatusBadge.Visibility = group || missing ? Visibility.Visible : Visibility.Collapsed;
            SummaryText.Text = group ? summary : UiTextCatalog.Get("Ui_NotSet");
            StatusBadge.SetResourceReference(Border.BackgroundProperty, missing ? "Brush.Node.WarningSurface" : "Brush.Action.IconHover");
            SummaryText.SetResourceReference(ForegroundProperty, missing ? "Brush.Node.Warning" : "Brush.Node.Summary");
            UpdateNodeState();
        }

        private string BuildSummary()
        {
            if (_cfg == null) return string.Empty;
            _cfg.arg ??= new ButtonConfigNodeArg();

            switch (_cfg.configType)
            {
                case ExConfigType.DesktopLayout:
                    return UiTextCatalog.Format("WsCount", _cfg.desktopLayout?.Windows.Count ?? 0);
                case ExConfigType.Combine:
                    return UiTextCatalog.Format(UiTextCatalog.SummarySteps, _cfg.logicChain?.Count ?? 0);
                case ExConfigType.OpenFolder:
                    if (string.IsNullOrWhiteSpace(_cfg.arg.path))
                    {
                        return UiTextCatalog.Get(UiTextCatalog.SummaryNotConfiguredFolder);
                    }

                    var folderName = Path.GetFileName(_cfg.arg.path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                    folderName = string.IsNullOrWhiteSpace(folderName) ? _cfg.arg.path : folderName;
                    return _cfg.arg.windowCorner == null
                        ? UiTextCatalog.Format(UiTextCatalog.SummaryOpenFolder, folderName)
                        : UiTextCatalog.Format(UiTextCatalog.SummaryOpenFolderWithCorner, folderName, _cfg.arg.windowCorner);
                case ExConfigType.Execute:
                    if (string.IsNullOrWhiteSpace(_cfg.arg.path))
                    {
                        return UiTextCatalog.Get(UiTextCatalog.SummaryNotConfiguredExecute);
                    }

                    var targetName = Path.GetFileName(_cfg.arg.path);
                    targetName = string.IsNullOrWhiteSpace(targetName) ? _cfg.arg.path : targetName;
                    return string.IsNullOrWhiteSpace(_cfg.arg.arguments)
                        ? UiTextCatalog.Format(UiTextCatalog.SummaryExecute, targetName)
                        : UiTextCatalog.Format(UiTextCatalog.SummaryExecute, $"{targetName} {_cfg.arg.arguments}");
                case ExConfigType.Notepad:
                    return UiTextCatalog.Get(UiTextCatalog.SummaryNotepad);
            }

            return string.Empty;
        }

        private void UpdateNodeState()
        {
            if (_cfg == null) return;
            var isCombine = _cfg.useChainLogic;
            AddChildBtn.Visibility = isCombine ? Visibility.Visible : Visibility.Collapsed;
            ExpandBtn.Visibility = isCombine ? Visibility.Visible : Visibility.Collapsed;
            ChildrenContainer.Visibility = isCombine && _cfg.IsExpanded ? Visibility.Visible : Visibility.Collapsed;
            ExpandIconMask.OpacityMask = (System.Windows.Media.Brush)FindResource(_cfg.IsExpanded ? "Icon.Expanded" : "Icon.Collapsed");
            MoreParamsBtn.Visibility = NeedsDetailPanel(_cfg.configType) ? Visibility.Visible : Visibility.Collapsed;
        }

        private bool NeedsDetailPanel(ExConfigType configType)
        {
            return configType is ExConfigType.OpenFolder or ExConfigType.Execute or ExConfigType.DesktopLayout;
        }

        private void RenderChildren()
        {
            ChildrenContainer.Children.Clear();
            if (_cfg == null || !_cfg.useChainLogic || _cfg.logicChain == null)
            {
                return;
            }

            foreach (var child in _cfg.logicChain)
            {
                var view = new SubConfigView();
                view._prefix = _path + ".";
                view.SetData(child, _depth + 1, _cfg, ChildrenContainer.Children.Count + 1);
                ChildrenContainer.Children.Add(view);
            }
        }

        private void NameTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_cfg == null)
            {
                return;
            }

            _cfg.name = NameTextBox.Text;
            EmitUpdate();
        }

        private void MoreParamsBtn_Click(object sender, RoutedEventArgs e)
        {
            if (ConfigNode.configType == ExConfigType.DesktopLayout)
            {
                var editor = new LayoutWindow(ConfigNode) { Owner = Window.GetWindow(this) };
                if (editor.ShowDialog() == true)
                {
                    editor.Draft.Apply(ConfigNode);
                    NameTextBox.Text = ConfigNode.name;
                    RefreshNodeDisplay();
                    EmitUpdate();
                }
                return;
            }
            var detailWindow = new NodeDetailWindow
            {
                Owner = Window.GetWindow(this)
            };
            detailWindow.Init(ConfigNode);

            if (detailWindow.ShowDialog() == true)
            {
                RefreshNodeDisplay();
                EmitUpdate();
            }
        }

        private void AddChildBtn_Click(object sender, RoutedEventArgs e)
        {
            if (_cfg == null || !_cfg.useChainLogic)
            {
                return;
            }

            _cfg.logicChain ??= new List<ButtonConfig>();

            var newChild = new ButtonConfig
            {
                id = ConfigManager.Instance.ReserveNextId(),
                name = UiTextCatalog.Get(UiTextCatalog.NewStepName),
                configType = ExConfigType.Execute,
                Parent = _cfg
            };

            _cfg.logicChain.Add(newChild);
            _cfg.IsExpanded = true;

            RefreshNodeDisplay();
            RenderChildren();
            EmitUpdate();
        }

        private void ExpandBtn_Click(object sender, RoutedEventArgs e)
        {
            if (_cfg == null) return;
            _cfg.IsExpanded = !_cfg.IsExpanded;
            UpdateNodeState();

            if (_cfg.IsExpanded)
            {
                RenderChildren();
            }
        }

        private void TypeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isBinding || TypeComboBox.SelectedItem == null || _cfg == null)
            {
                return;
            }

            if (TypeComboBox.SelectedValue is ExConfigType newType)
            {
                if (newType == ExConfigType.DesktopLayout)
                {
                    if (_depth != 0) return;
                    _cfg.desktopLayout ??= new();
                }
                _cfg.configType = newType;

                if (_cfg.useChainLogic)
                {
                    _cfg.logicChain ??= new List<ButtonConfig>();
                }

                _cfg.arg ??= new ButtonConfigNodeArg();
                _cfg.IsExpanded = _cfg.useChainLogic;
                RefreshNodeDisplay();
                RenderChildren();
                EmitUpdate();
            }
        }

        private void DeleteBtn_Click(object sender, RoutedEventArgs e)
        {
            EVENT.emit(EventIds.ON_CONFIG_NODE_DELETE_REQUEST, this, new ConfigNodeEventArg
            {
                Data = ConfigNode,
                ParentId = ConfigNode.Parent?.id ?? 0
            });
        }

        private void EmitUpdate()
        {
            EVENT.emit(EventIds.ON_CONFIG_NODE_UPDATED, this, new ConfigNodeEventArg
            {
                Data = ConfigNode
            });
        }

        /// <summary>
        /// 根节点抓取角和子节点握把共用入口，捕获鼠标以支持快速移出手柄后继续拖动。
        /// </summary>
        internal void DragHandle_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (sender is not FrameworkElement handle || _cfg == null)
            {
                return;
            }
            _dragStartPoint = e.GetPosition(handle);
            // 两种握把均位于快照行内，滚动和展开子树不改变抓取点。
            _dragGrabOffset = e.GetPosition(NodeBorder);
            _canStartDrag = handle.CaptureMouse();
            e.Handled = true;
        }

        /// <summary>
        /// 两类手柄超过系统阈值后释放捕获，将预览、滚动和排序交给编辑器。
        /// </summary>
        internal void DragHandle_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (sender is not FrameworkElement handle)
            {
                return;
            }
            if (e.LeftButton != System.Windows.Input.MouseButtonState.Pressed)
            {
                _canStartDrag = false;
                if (handle.IsMouseCaptured)
                {
                    handle.ReleaseMouseCapture();
                }
                return;
            }
            if (!_canStartDrag || _cfg == null)
            {
                return;
            }
            var currentPosition = e.GetPosition(handle);
            if (Math.Abs(currentPosition.X - _dragStartPoint.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(currentPosition.Y - _dragStartPoint.Y) < SystemParameters.MinimumVerticalDragDistance)
            {
                return;
            }
            _canStartDrag = false;
            handle.ReleaseMouseCapture();
            e.Handled = true;
            if (Window.GetWindow(this) is AddConfigPanel editor)
            {
                editor.DragNode(this, _cfg, _dragGrabOffset);
            }
        }

        /// <summary>点击后松手或捕获丢失时取消待启动拖拽，防止下一次移动误触发。</summary>
        internal void DragHandle_EndCapture(object sender, System.Windows.Input.MouseEventArgs e)
        {
            _canStartDrag = false;
            if (sender is FrameworkElement handle && handle.IsMouseCaptured)
            {
                handle.ReleaseMouseCapture();
            }
        }
    }
}
