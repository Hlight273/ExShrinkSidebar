using ExShrinkSidebar.Script.Core;
using ExShrinkSidebar.Script.Core.Event;
using ExShrinkSidebar.Script.Model;
using ExShrinkSidebar.Script.Utils;
using ExShrinkSidebar.UI.ViewModels.Common;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Forms = System.Windows.Forms;
using HorizontalAlignment = System.Windows.HorizontalAlignment;

namespace ExShrinkSidebar.UI.Views.MainWindow
{
    public partial class MainWindow : WindowBase
    {
        private DockManager? dockMgr;
        private static bool _placementRestored;

        public MainWindow()
        {
            InitializeComponent();
            Loaded += Init;
        }

        protected override void RegisterEvents()
        {
            EVENT.on<DockModelArg>(EventIds.ON_DOCK_MODEL_CHANGED, (sender, e) => updateView(e.oldModel, e.newModel));
            EVENT.on<ConfigSavedEventArg>(EventIds.ON_CONFIG_SAVED, (sender, e) => refreshButtons());
        }

        void Init(object sender, RoutedEventArgs e)
        {
            if (!_placementRestored)
            {
                _placementRestored = true;
                DockState.RestorePlacement(ConfigManager.Instance.Config.dockPlacement);
            }
            dockMgr = new DockManager(this);
            updateView(null, DockState.Model);
        }

        protected override void Cleanup()
        {
            dockMgr?.Cleanup();
            dockMgr = null;
            base.Cleanup();
        }

        void updateView(DockModel oldModel, DockModel newModel)
        {
            if (newModel == null)
            {
                return;
            }

            // 换屏和换边是主动重定位，清除旧记录，避免切回来又跳到旧位置。
            if (oldModel != null && (oldModel.edge != newModel.edge || oldModel.screenIndex != newModel.screenIndex))
            {
                var manager = ConfigManager.Instance;
                if (manager.Config.dockPlacement != null)
                    manager.UpdateAndSave(manager.Config, positionOnly: true);
            }

            if (oldModel != null && oldModel.screenIndex != newModel.screenIndex)
            {
                (System.Windows.Application.Current as App)?.RecreateMainWindow();
                return;
            }

            if (oldModel == null || oldModel.edge != newModel.edge)
            {
                Debug.WriteLine("Dock edge changed");
                dockMgr?.updateEdgePosition();
                updateDockPositionToggleView(newModel.edge);
            }

            SetupDragBar();
            refreshButtons();
        }

        void refreshButtons()
        {
            var config = ConfigManager.Instance.Config;
            var visibleButtons = GetVisibleDockButtons(config.Active.buttons);

            int currentCount = ButtonPanel.Children.Count;
            int targetCount = visibleButtons.Count;
            for (int i = targetCount; i < currentCount; i++)
            {
                if (i < ButtonPanel.Children.Count)
                {
                    ButtonPanel.Children[i].Visibility = Visibility.Collapsed;
                }
            }

            for (int i = 0; i < targetCount; i++)
            {
                var b = visibleButtons[i];
                if (i < currentCount)
                {
                    if (ButtonPanel.Children[i] is IconButton existingBtn)
                    {
                        existingBtn.Visibility = Visibility.Visible;
                        existingBtn.SetData(b);
                    }
                }
                else
                {
                    var btn = new IconButton();
                    btn.SetData(b);
                    btn.Margin = new Thickness(8);
                    ButtonPanel.Children.Add(btn);
                }
            }
            var orientation = ScreenHelper.getMainLayoutOrientation(DockState.CurrentEdge);
            ButtonPanel.Orientation = InnerPanel.Orientation = orientation;
            dockMgr?.ResizeForButtons(targetCount);

        }

        private List<ButtonConfig> GetVisibleDockButtons(IEnumerable<ButtonConfig> buttons)
        {
            var capacity = GetDockButtonCapacity();
            // Dock 与编辑器共用根列表顺序，旧展示序号不再参与筛选或去重。
            return buttons.Take(capacity).ToList();
        }

        private int GetDockButtonCapacity()
        {
            const double dockLengthRatio = 0.9;
            const double buttonSizeDip = 72;
            const double buttonMarginDip = 16;
            const int reservedSlotCount = 3;

            var screenBounds = ScreenHelper.GetBounds(DockState.CurrentScreenIndex);
            var physicalLength = DockState.curDockOrientation == DockOrientation.Horizontal
                ? screenBounds.Width
                : screenBounds.Height;
            var scale = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1d;
            var buttonFootprint = (buttonSizeDip + buttonMarginDip) * scale;

            return Math.Max(0, (int)Math.Floor(physicalLength * dockLengthRatio / buttonFootprint) - reservedSlotCount);
        }

        #region Drag Logic
        private bool isDragging = false;
        private System.Windows.Point startMouseScreen;
        private double startLeft;
        private double startTop;

        private double GetWindowWidthForClamp()
        {
            var width = Width;
            if (double.IsNaN(width) || width <= 0)
            {
                width = ActualWidth;
            }

            return width;
        }

        private double GetWindowHeightForClamp()
        {
            var height = Height;
            if (double.IsNaN(height) || height <= 0)
            {
                height = ActualHeight;
            }

            return height;
        }

        private Matrix TransformFromDevice
        {
            get
            {
                var source = PresentationSource.FromVisual(this);
                return source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
            }
        }

        private System.Windows.Point PixelsToDip(System.Drawing.Point point) => TransformFromDevice.Transform(new System.Windows.Point(point.X, point.Y));

        private Rect ScreenBoundsToDip(System.Drawing.Rectangle bounds)
        {
            var topLeft = PixelsToDip(bounds.Location);
            var bottomRight = PixelsToDip(new System.Drawing.Point(bounds.Right, bounds.Bottom));
            return new Rect(topLeft, bottomRight);
        }

        private void DragBar_MouseDown(object sender, MouseButtonEventArgs e)
        {
            isDragging = true;

            // 暂停Dock逻辑
            dockMgr?.Pause();

            var cursorPos = Forms.Control.MousePosition;
            startMouseScreen = PixelsToDip(cursorPos);

            startLeft = Left;
            startTop = Top;

            Mouse.Capture(DragBar, CaptureMode.Element);
        }

        private void DragBar_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (!isDragging) return;

            var cursorPos = Forms.Control.MousePosition;
            var screenPos = PixelsToDip(cursorPos);

            double dx = screenPos.X - startMouseScreen.X;
            double dy = screenPos.Y - startMouseScreen.Y;

            var bound = ScreenBoundsToDip(ScreenHelper.GetBounds(DockState.CurrentScreenIndex));

            switch (DockState.CurrentEdge)
            {
                case DockEdge.Top:
                case DockEdge.Bottom:
                    var width = GetWindowWidthForClamp();

                    double newLeft = startLeft + dx;

                    if (newLeft < bound.Left)
                        newLeft = bound.Left;

                    if (newLeft + width > bound.Right)
                        newLeft = bound.Right - width;

                    Left = newLeft;

                    break;

                case DockEdge.Left:
                case DockEdge.Right:
                    var height = GetWindowHeightForClamp();

                    double newTop = startTop + dy;

                    if (newTop < bound.Top)
                        newTop = bound.Top;

                    if (newTop + height > bound.Bottom)
                        newTop = bound.Bottom - height;

                    Top = newTop;

                    break;
            }
        }

        private void DragBar_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!isDragging) return;
            isDragging = false;

            Mouse.Capture(null);

            dockMgr?.Resume();

            // 点击拖动条不应把默认居中变为手动定位，只有沿边移动后才写盘。
            bool horizontal = DockState.curDockOrientation == DockOrientation.Horizontal;
            if (Math.Abs(horizontal ? Left - startLeft : Top - startTop) < 0.5) return;
            var screen = ScreenHelper.GetScreen(DockState.CurrentScreenIndex);
            var bounds = ScreenBoundsToDip(screen.Bounds);
            var offset = horizontal ? Left - bounds.Left : Top - bounds.Top;
            var manager = ConfigManager.Instance;
            var placement = new DockPlacement(screen.DeviceName, DockState.CurrentEdge, Math.Max(0, offset));
            if (!manager.UpdateAndSave(manager.Config, positionOnly: true, placement: placement))
                refreshButtons();
        }

        #endregion

        #region DragBar Layout
        private const int DRAG_BAR_SIZE = 10;
        private static readonly System.Windows.Input.Cursor HORIZONTAL_CURSOR = System.Windows.Input.Cursors.SizeWE;
        private static readonly System.Windows.Input.Cursor VERTICAL_CURSOR = System.Windows.Input.Cursors.SizeNS;

        void SetupDragBar()
        {
            if (DockState.curDockOrientation == DockOrientation.Horizontal)// 水平方向
            {
                DragBar.Height = DRAG_BAR_SIZE;
                DragBar.Width = double.NaN;
                DragBar.VerticalAlignment = DockState.CurrentEdge == DockEdge.Top
                    ? VerticalAlignment.Bottom
                    : VerticalAlignment.Top;
                DragBar.HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch;
                DragBar.Cursor = HORIZONTAL_CURSOR;
            }
            else// 垂直方向
            {
                DragBar.Width = DRAG_BAR_SIZE;
                DragBar.Height = double.NaN;
                DragBar.HorizontalAlignment = DockState.CurrentEdge == DockEdge.Left
                    ? System.Windows.HorizontalAlignment.Right
                    : System.Windows.HorizontalAlignment.Left;
                DragBar.VerticalAlignment = VerticalAlignment.Stretch;
                DragBar.Cursor = VERTICAL_CURSOR;
            }
        }
        #endregion


        private readonly Dictionary<DockEdge, (HorizontalAlignment Horiz, VerticalAlignment Vert)> toggleButtonAlignMap
            = new Dictionary<DockEdge, (HorizontalAlignment Horiz, VerticalAlignment Vert)>()
        {
            { DockEdge.Top, (HorizontalAlignment.Right, VerticalAlignment.Center) },
            { DockEdge.Left, (HorizontalAlignment.Center, VerticalAlignment.Bottom) },
            { DockEdge.Right, (HorizontalAlignment.Center, VerticalAlignment.Bottom) },
            { DockEdge.Bottom, (HorizontalAlignment.Right, VerticalAlignment.Center) }
        };

        private void updateDockPositionToggleView(DockEdge edge)
        {
            if (toggleButtonAlignMap.TryGetValue(edge, out var align))
            {
                dockPositionToggle.HorizontalAlignment = align.Horiz;
                dockPositionToggle.VerticalAlignment = align.Vert;
            }

        }
    }
}
