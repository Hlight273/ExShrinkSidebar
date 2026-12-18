using ExShrinkSidebar.Script.Core;
using ExShrinkSidebar.Script.Core.Event;
using ExShrinkSidebar.Script.Localization;
using ExShrinkSidebar.Script.Model;
using ExShrinkSidebar.Script.Utils;
using ExShrinkSidebar.UI.ViewModels.Common;
using System.Runtime.InteropServices;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Button = System.Windows.Controls.Button;
using WpfContextMenu = System.Windows.Controls.ContextMenu;
using MenuItem = System.Windows.Controls.MenuItem;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Separator = System.Windows.Controls.Separator;

namespace ExShrinkSidebar.UI.Views.MainWindow
{
    public partial class MainWindow : WindowBase
    {
        private DockManager? dockMgr;
        private Button? _pressedHandle;
        private System.Drawing.Point _pressPoint;
        private System.Drawing.Point? _lastCursor;
        private System.Drawing.Rectangle _originBounds;
        private DockLayout? _originLayout;
        private Forms.Screen? _originScreen;
        private DockDragSession? _drag;
        private DockDragPreview? _preview;
        private TimeSpan? _lastDragFrame;
        private long _nextTopologyCheck;
        // 拖动时低频复核屏幕变化，松手提交前仍立即完整校验。
        private const int TopologyCheckIntervalMs = 120;
        private WpfContextMenu? _menu;
        private bool _suppressRightMenu;
        private bool _suppressLeftRelease;
        // 原生窗口创建与显示会同步派发 WPF 事件；渲染期间延迟结束会话，避免关闭正在定位的预览。
        private bool _renderingDrag;
        private bool? _pendingDragEnd;
        private System.Drawing.Point? _pendingReleasePoint;
        private Exception? _pendingPreviewFailure;
        // 捕获期间轮询 Escape 可处理未获得前景焦点的 Dock。
        private readonly DispatcherTimer _dragTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };

        internal bool InitiallyShown { get; set; }
        internal StackPanel InnerPanel => Chrome.InnerPanel;
        internal StackPanel ButtonPanel => Chrome.ButtonPanel;
#if DEBUG
        internal WpfContextMenu? AcceptanceMenu => _menu;
        internal DockManager AcceptanceDockManager => dockMgr!;
#endif

        public MainWindow()
        {
            InitializeComponent();
#if DEBUG
            // 交互验收模式将独立 Dock 暴露为可选窗口，便于输入与截图工具定位。
            if (UiAcceptance.Active && !UiAcceptance.Automatic) ShowInTaskbar = true;
#endif
            Loaded += Init;
            Deactivated += (_, _) => EndDrag(false);
            PreviewMouseLeftButtonDown += (_, _) => _suppressLeftRelease = false;
            PreviewMouseLeftButtonUp += (_, e) =>
            {
                if (_suppressLeftRelease)
                {
                    e.Handled = true;
                    _suppressLeftRelease = false;
                }
            };
            _dragTimer.Tick += OnDragTimer;
            foreach (var handle in Chrome.Handles)
            {
                handle.PreviewMouseLeftButtonDown += HandleDown;
                handle.PreviewMouseLeftButtonUp += HandleUp;
                handle.PreviewMouseMove += HandleMove;
                handle.LostMouseCapture += HandleLostCapture;
                handle.PreviewMouseRightButtonDown += HandleRightDown;
                handle.PreviewMouseRightButtonUp += HandleRightUp;
                handle.PreviewKeyDown += HandleKeyDown;
                handle.Click += (_, _) => OpenMenu(handle, PlacementMode.Bottom);
            }
        }

        protected override void RegisterEvents()
        {
            EVENT.on<DockModelArg>(EventIds.ON_DOCK_MODEL_CHANGED, (sender, e) => UpdateView(e.oldModel, e.newModel));
            EVENT.on<ConfigSavedEventArg>(EventIds.ON_CONFIG_SAVED, (sender, e) =>
            {
                EndDrag(false);
                RefreshButtons();
            });
            EVENT.on<LanguageChangedEventArg>(EventIds.ON_LANGUAGE_CHANGED, (sender, e) => Chrome.UpdateLanguage());
        }

        /// <summary>只在首窗恢复磁盘位置；重建后沿用同一份会话状态。</summary>
        private void Init(object sender, RoutedEventArgs e)
        {
            if (!DockState.PlacementRestored)
                DockState.RestorePlacement(ConfigManager.Instance.Config.dockPlacement);
            dockMgr = new DockManager(this);
            RefreshButtons(InitiallyShown
#if DEBUG
                || UiAcceptance.Active
#endif
                );
        }

        protected override void Cleanup()
        {
            EndDrag(false);
            _dragTimer.Stop();
            if (_menu != null) _menu.IsOpen = false;
            dockMgr?.Cleanup();
            dockMgr = null;
            base.Cleanup();
        }

        /// <summary>同屏重布局；跨屏只重建一次并保留此前显隐状态。</summary>
        private void UpdateView(DockModel oldModel, DockModel newModel)
        {
            EndDrag(false);
            if (_menu != null) _menu.IsOpen = false;
            bool shown = dockMgr?.IsShown == true;
            if (oldModel.screenIndex != newModel.screenIndex)
            {
                (System.Windows.Application.Current as App)?.RecreateMainWindow(shown);
                return;
            }
            RefreshButtons(shown);
        }

        /// <summary>按正式方案列表顺序和共享容量刷新内容。</summary>
        private void RefreshButtons(bool? shown = null)
        {
            var buttons = ConfigManager.Instance.Config.Active.buttons;
            var layout = DockLayout.Calculate(ScreenHelper.GetScreen(DockState.CurrentScreenIndex), DockState.CurrentEdge, buttons.Count);
            Chrome.Apply(layout, buttons);
            dockMgr?.ApplyLayout(layout, shown ?? dockMgr.IsShown, preserveAnimation: shown == null);
        }

        /// <summary>捕获手柄并记录起始物理位置，单击只提供按压反馈。</summary>
        private void HandleDown(object sender, MouseButtonEventArgs e)
        {
            if (_pressedHandle != null || _menu != null || dockMgr == null ||
                !ScreenHelper.IsValidScreenIndex(DockState.CurrentScreenIndex)) return;
            e.Handled = true;
            var handle = (Button)sender;
            // 使用按下事件记录的坐标，而不是事件处理时可能已移动的系统指针。
            var eventPoint = PointToScreen(e.GetPosition(this));
            _pressPoint = new System.Drawing.Point((int)Math.Round(eventPoint.X), (int)Math.Round(eventPoint.Y));
            handle.Focus();
            dockMgr.Pause();
            _originBounds = dockMgr.PhysicalBounds;
            _originScreen = ScreenHelper.GetScreen(DockState.CurrentScreenIndex);
            _originLayout = DockLayout.Calculate(_originScreen, DockState.CurrentEdge, ConfigManager.Instance.Config.Active.buttons.Count);
            _pressedHandle = handle;
            _suppressRightMenu = false;
            handle.Tag = "Pressed";
            if (!Mouse.Capture(handle, CaptureMode.Element))
            {
                EndDrag(false);
                return;
            }
            _dragTimer.Start();
            CompositionTarget.Rendering += OnDragFrame;
        }

        /// <summary>仅在已捕获手柄时更新拖动。</summary>
        private void HandleMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (_pressedHandle != null)
            {
                e.Handled = true;
                // 首次越过阈值立即反馈，后续只在显示帧采样最新坐标。
                if (_drag == null) UpdateDrag();
            }
        }

        /// <summary>同一显示帧可能因布局变化再次回调，只定位一次镜像。</summary>
        private void OnDragFrame(object? sender, EventArgs e)
        {
            var time = ((RenderingEventArgs)e).RenderingTime;
            if (_lastDragFrame == time) return;
            _lastDragFrame = time;
            UpdateDrag();
        }

        /// <summary>超过系统阈值才创建镜像，并始终使用物理指针位置计算候选。</summary>
        private void UpdateDrag()
        {
            if (_renderingDrag || _pressedHandle == null || _originLayout == null || _originScreen == null) return;
            _renderingDrag = true;
            try
            {
                var cursor = Forms.Control.MousePosition;
                if (!TryBeginDrag(cursor)) return;
                if (_preview == null)
                {
                    _preview = new DockDragPreview();
                    _preview.Failed += ReportPreviewFailure;
                }

                if (_lastCursor == cursor) return;
                _lastCursor = cursor;

                var buttons = ConfigManager.Instance.Config.Active.buttons;
                var frame = _drag!.Update(cursor, buttons.Count);
                _preview.Render(frame, buttons);
                // 显示预览时若系统同步通知失焦或取消，结束请求将在 finally 统一执行。
                if (_pendingDragEnd == null)
                {
                    double opacity = _originBounds.IntersectsWith(frame.Rectangle) ? 0 : 0.25;
                    if (Chrome.Opacity != opacity) Chrome.Opacity = opacity;
                }
            }
            catch (Exception ex)
            {
                // 用户取消时出现的晚到窗口消息不应被包装为预览故障。
                if (_pendingDragEnd != false) ReportPreviewFailure(ex);
            }
            finally
            {
                _renderingDrag = false;
                var failure = _pendingPreviewFailure;
                var end = _pendingDragEnd;
                var releasePoint = _pendingReleasePoint;
                _pendingPreviewFailure = null;
                _pendingDragEnd = null;
                _pendingReleasePoint = null;
                if (failure != null) ReportPreviewFailure(failure);
                else if (end.HasValue) EndDrag(end.Value, releasePoint);
            }
        }

        /// <summary>统一移动和快速松手入口的系统阈值、原屏有效性检查与临时会话初始化。</summary>
        private bool TryBeginDrag(System.Drawing.Point cursor)
        {
            if (_drag != null) return true;
            if (_originLayout == null || _originScreen == null) return false;

            double scale = _originLayout.Scale;
            if (Math.Abs(cursor.X - _pressPoint.X) < SystemParameters.MinimumHorizontalDragDistance * scale &&
                Math.Abs(cursor.Y - _pressPoint.Y) < SystemParameters.MinimumVerticalDragDistance * scale)
                return false;
            if (!Forms.Screen.AllScreens.Any(screen => screen.DeviceName == _originScreen.DeviceName &&
                screen.Bounds == _originLayout.Bounds))
            {
                EndDrag(false);
                return false;
            }

            _drag = new DockDragSession(_originScreen, _originLayout, _originBounds, _pressPoint);
            return true;
        }

        /// <summary>记录发布版异常堆栈，清理拖动会话并告知用户日志位置。</summary>
        private void ReportPreviewFailure(Exception exception)
        {
            if (_renderingDrag)
            {
                _pendingPreviewFailure ??= exception;
                _pendingDragEnd = false;
                return;
            }
            if (_pressedHandle == null) return;
            System.Diagnostics.Trace.TraceError(exception.ToString());
            string message = UiTextCatalog.Get("Ui_DockPreviewFailed");
            try
            {
                string directory = Path.GetDirectoryName(ResHelper.GetButtonConfigPath())!;
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, "dock-preview-error.log");
                // 日志仅保留最近的异常，避免长期重复拖动故障造成无限增长。
                const long maxLogBytes = 512 * 1024;
                if (File.Exists(path) && new FileInfo(path).Length > maxLogBytes)
                    File.WriteAllText(path, string.Empty);
                File.AppendAllText(path, $"[{DateTimeOffset.Now:O}] {exception}{Environment.NewLine}");
                message += Environment.NewLine + UiTextCatalog.Format("Ui_DockPreviewLog", path);
            }
            catch (Exception logError)
            {
                System.Diagnostics.Trace.TraceError(logError.ToString());
            }
            EndDrag(false);
            System.Windows.MessageBox.Show(message, "ExShrinkSidebar", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        /// <summary>松手前更新候选，未超过阈值的单击不写盘。</summary>
        private void HandleUp(object sender, MouseButtonEventArgs e)
        {
            if (_pressedHandle == null) return;
            e.Handled = true;
            // 松手事件也使用对应坐标。短促拖动可能尚未来得及渲染一帧，仍应核对其有效落点。
            var eventPoint = PointToScreen(e.GetPosition(this));
            var releasePoint = new System.Drawing.Point((int)Math.Round(eventPoint.X), (int)Math.Round(eventPoint.Y));
            try
            {
                EndDrag(TryBeginDrag(releasePoint), releasePoint);
            }
            catch (Exception ex)
            {
                ReportPreviewFailure(ex);
            }
        }

        /// <summary>意外失捕视为取消，避免预览残留。</summary>
        private void HandleLostCapture(object sender, MouseEventArgs e) => EndDrag(false);

        /// <summary>拖动期间按右键取消并抑制随后的菜单。</summary>
        private void HandleRightDown(object sender, MouseButtonEventArgs e)
        {
            if (_pressedHandle == null) return;
            _suppressRightMenu = true;
            EndDrag(false);
            e.Handled = true;
        }

        /// <summary>普通右键抬起打开菜单，取消的右键序列直接忽略。</summary>
        private void HandleRightUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (_suppressRightMenu)
            {
                _suppressRightMenu = false;
                _dragTimer.Stop();
                return;
            }
            if (_pressedHandle == null) OpenMenu((Button)sender, PlacementMode.MousePoint);
        }

        /// <summary>支持键盘打开菜单和取消拖动。</summary>
        private void HandleKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Escape && _pressedHandle != null)
            {
                EndDrag(false);
                e.Handled = true;
            }
            else if (_pressedHandle == null && (e.Key == Key.Enter || e.Key == Key.Space || e.Key == Key.Apps ||
                (e.Key == Key.F10 && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))))
            {
                e.Handled = true;
                OpenMenu((Button)sender, PlacementMode.Bottom);
            }
        }

        /// <summary>独立监听取消输入和屏幕失效，即使指针静止也能结束拖动。</summary>
        private void OnDragTimer(object? sender, EventArgs e)
        {
            if (_pressedHandle == null)
            {
                // 取消后右键可能在窗口外松开，此时不会收到 WPF 的右键抬起事件。
                if ((GetAsyncKeyState(0x02) & 0x8000) == 0)
                {
                    _suppressRightMenu = false;
                    _dragTimer.Stop();
                }
                return;
            }
            if ((GetAsyncKeyState(0x1B) & 0x8000) != 0)
            {
                EndDrag(false);
                return;
            }
            if ((GetAsyncKeyState(0x02) & 0x8000) != 0)
            {
                _suppressRightMenu = true;
                EndDrag(false);
                return;
            }
            if (_drag != null && Environment.TickCount64 >= _nextTopologyCheck)
            {
                _nextTopologyCheck = Environment.TickCount64 + TopologyCheckIntervalMs;
                try
                {
                    if (!_drag.IsTopologyCurrent) EndDrag(false);
                }
                catch (Exception ex) { ReportPreviewFailure(ex); }
            }
        }

        /// <summary>先结束捕获会话并清理预览，再提交位置；主动释放捕获不会二次取消。</summary>
        private void EndDrag(bool commit, System.Drawing.Point? releasePoint = null)
        {
            if (_pressedHandle == null) return;
            if (_renderingDrag)
            {
                // 取消优先；松手位置固定为当时的指针，而非稍后处理结束时的位置。
                _pendingDragEnd = _pendingDragEnd == false ? false : commit;
                if (commit) _pendingReleasePoint = releasePoint;
                return;
            }

            DockPlacement? placement = null;
            try
            {
                if (commit && _drag?.IsTopologyCurrent == true && releasePoint.HasValue)
                    placement = _drag.Update(releasePoint.Value, ConfigManager.Instance.Config.Active.buttons.Count).Placement;
            }
            catch (Exception ex)
            {
                ReportPreviewFailure(ex);
                return;
            }

            if (!commit && Mouse.LeftButton == MouseButtonState.Pressed)
                _suppressLeftRelease = true;
            var handle = _pressedHandle;
            var preview = _preview;
            _pressedHandle = null;
            _preview = null;
            if (!_suppressRightMenu) _dragTimer.Stop();
            _drag = null;
            CompositionTarget.Rendering -= OnDragFrame;
            _lastDragFrame = null;
            _nextTopologyCheck = 0;
            _lastCursor = null;
            _originLayout = null;
            _originScreen = null;
            handle.Tag = null;
            if (Mouse.Captured == handle) Mouse.Capture(null);
            try
            {
                if (preview != null)
                {
                    preview.Failed -= ReportPreviewFailure;
                    preview.Dispose();
                }
            }
            finally
            {
                Chrome.Opacity = 1;
                dockMgr?.Resume();
            }
            if (placement != null) DockState.Commit(placement);
        }

        /// <summary>鼠标和键盘共用动态停靠菜单，禁用与其他显示器接壤的边。</summary>
        private void OpenMenu(Button handle, PlacementMode placement)
        {
            if (_pressedHandle != null || _menu != null || dockMgr == null) return;
            dockMgr.Pause();
            var menu = new WpfContextMenu { PlacementTarget = handle, Placement = placement };
            menu.SetResourceReference(StyleProperty, "Dock.Menu");
            _menu = menu;
            foreach (var edge in Enum.GetValues<DockEdge>())
            {
                bool connected = ScreenHelper.IsEdgeConnected(DockState.CurrentScreenIndex, edge);
                var label = UiTextCatalog.Get("Ui_Dock" + edge);
                var item = new MenuItem
                {
                    Header = connected ? label + " · " + UiTextCatalog.Get("Ui_DockConnected") : label,
                    IsChecked = edge == DockState.CurrentEdge,
                    IsCheckable = true,
                    IsEnabled = !connected
                };
                item.SetResourceReference(StyleProperty, "Dock.MenuItem");
                item.Click += (_, _) => DockState.CenterOn(DockState.CurrentScreenIndex, edge);
                menu.Items.Add(item);
            }

            menu.Items.Add(new Separator());
            var screens = Forms.Screen.AllScreens;
            for (int i = 0; i < screens.Length; i++)
            {
                var screen = screens[i];
                bool available = DockState.TryGetAvailableEdge(i, DockState.CurrentEdge, out _);
                var label = UiTextCatalog.Format("Ui_DockScreen", i + 1, screen.DeviceName);
                bool selected = i == DockState.CurrentScreenIndex;
                var item = new MenuItem
                {
                    Header = available ? label : label + " · " + UiTextCatalog.Get("Ui_DockNoEdge"),
                    IsCheckable = true,
                    IsChecked = selected,
                    IsEnabled = available && !selected
                };
                item.SetResourceReference(StyleProperty, "Dock.MenuItem");
                item.Click += (_, _) =>
                {
                    int index = Array.FindIndex(Forms.Screen.AllScreens, candidate => candidate.DeviceName == screen.DeviceName);
                    DockState.SetScreenIndex(index);
                };
                menu.Items.Add(item);
            }

            menu.Items.Add(new Separator());
            var center = new MenuItem { Header = UiTextCatalog.Get("Ui_DockCenter") };
            center.SetResourceReference(StyleProperty, "Dock.MenuItem");
            center.Click += (_, _) => DockState.CenterOn(DockState.CurrentScreenIndex, DockState.CurrentEdge);
            menu.Items.Add(center);
            if (DockState.PlacementSavePending)
            {
                var retry = new MenuItem { Header = UiTextCatalog.Get("Ui_DockRetry") };
                retry.SetResourceReference(StyleProperty, "Dock.MenuItem");
                retry.Click += (_, _) => DockState.RetrySave();
                menu.Items.Add(retry);
            }

            menu.Closed += (_, _) =>
            {
                if (_menu != menu) return;
                _menu = null;
                dockMgr?.Resume();
            };
            menu.IsOpen = true;
        }

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int virtualKey);
    }
}
