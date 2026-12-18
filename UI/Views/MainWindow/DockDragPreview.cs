using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using ExShrinkSidebar.Script.Core;
using ExShrinkSidebar.Script.Model;
using Color = System.Windows.Media.Color;

namespace ExShrinkSidebar.UI.Views.MainWindow;

/// <summary>使用 WPF HwndSource 承载透明预览，原生窗口从创建时即禁止激活和命中。</summary>
internal sealed class DockPreviewWindow
{
    // 预览是独立的无边框置顶工具窗口，所有样式在创建 HWND 时同时生效。
    private const int PopupStyle = unchecked((int)0x80000000);
    private const int TopmostToolWindow = 0x00000008 | 0x00000080;
    private const int Transparent = 0x00000020;
    private const int NoActivate = 0x08000000;
    // 原生定位只移动或修改尺寸，不调整层级、不激活窗口。
    private const uint PositionFlags = 0x0010 | 0x0200 | 0x0004;
    private const uint NoSize = 0x0001;
    private const uint ShowWindowFlag = 0x0040;
    private const int HideWindow = 0;

    private readonly FrameworkElement _visual;
    private HwndSource? _source;
    private Rectangle _target;
    private double _targetScale;
    private bool _disposed;
    private bool _visible;
    private bool _dpiSyncPending;

    /// <summary>异步 DPI 重定位失败通知所属拖动会话统一收尾。</summary>
    internal event Action<Exception>? Failed;

    internal DockPreviewWindow(FrameworkElement visual)
    {
        _visual = visual;
        _visual.IsHitTestVisible = false;
        _visual.Focusable = false;
    }

#if DEBUG
    internal FrameworkElement AcceptanceVisual => _visual;
    internal IntPtr AcceptanceHandle => _source?.Handle ?? IntPtr.Zero;
    internal bool AcceptanceVisible => _visible;
#endif

    /// <summary>直接创建目标屏幕的 WPF 原生宿主，避免 Window.Show 和跨 DPI 属性同步夺取鼠标捕获。</summary>
    internal void Place(Rectangle rectangle, double scale)
    {
        if (_disposed) return;
        bool scaleChanged = _targetScale != scale;
        if (_visible && !scaleChanged && _target == rectangle) return;
        // 同尺寸移动直接提交目标位置，跨 DPI 时由异步校正读取真实窗口矩形。
        bool moveOnly = _visible && !scaleChanged && _target.Size == rectangle.Size && !_dpiSyncPending;
        _target = rectangle;
        if (moveOnly && _source != null)
        {
            if (!SetWindowPos(_source.Handle, IntPtr.Zero, rectangle.X, rectangle.Y, 0, 0, PositionFlags | NoSize))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), "SetWindowPos");
            return;
        }
        if (_source == null)
        {
            var parameters = new HwndSourceParameters("ExShrinkSidebar Dock Preview", rectangle.Width, rectangle.Height)
            {
                WindowStyle = PopupStyle,
                ExtendedWindowStyle = TopmostToolWindow | Transparent | NoActivate,
                PositionX = rectangle.X,
                PositionY = rectangle.Y,
                UsesPerPixelOpacity = true,
                HwndSourceHook = OnWindowMessage
            };
            _source = new HwndSource(parameters);
            _source.SizeToContent = SizeToContent.Manual;
            _source.DpiChanged += OnDpiChanged;
            _source.RootVisual = _visual;
        }
        if (scaleChanged)
        {
            // 宿主保留创建时的 DPI。镜像可能横跨两屏，视觉缩放必须跟随指针所在屏而非窗口中心。
            double ratio = scale / _source.CompositionTarget.TransformToDevice.M11;
            _visual.LayoutTransform = ratio == 1 ? Transform.Identity : new ScaleTransform(ratio, ratio);
            _targetScale = scale;
        }
        PositionNative(show: !_visible);
        _visible = true;
    }

    /// <summary>阻止 WPF 应用可能激活预览的 DPI 建议矩形，改由无激活定位校正最新目标。</summary>
    private void OnDpiChanged(object sender, HwndDpiChangedEventArgs e)
    {
        e.Handled = true;
        if (_dpiSyncPending || _disposed) return;
        _dpiSyncPending = true;
        _visual.Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(() =>
        {
            _dpiSyncPending = false;
            if (_disposed || !_visible || _source == null) return;
            try { PositionNative(show: false); }
            catch (Exception ex) { Failed?.Invoke(ex); }
        }));
    }

    /// <summary>仅在尺寸、位置或可见性变化时调用 Win32，显示时明确使用 NOACTIVATE。</summary>
    private void PositionNative(bool show)
    {
        if (_source == null || _disposed) return;
        IntPtr hwnd = _source.Handle;
        if (!GetWindowRect(hwnd, out var current))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), "GetWindowRect");
        bool sameSize = current.Right - current.Left == _target.Width && current.Bottom - current.Top == _target.Height;
        if (!show && sameSize && current.Left == _target.X && current.Top == _target.Y) return;
        uint flags = PositionFlags | (sameSize ? NoSize : 0) | (show ? ShowWindowFlag : 0);
        if (!SetWindowPos(hwnd, IntPtr.Zero, _target.X, _target.Y, _target.Width, _target.Height, flags))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), "SetWindowPos");
    }

    /// <summary>指针进入屏幕间隙时隐藏提示层，保留宿主供下一帧继续使用。</summary>
    internal void Hide()
    {
        if (!_visible || _source == null) return;
        ShowWindow(_source.Handle, HideWindow);
        _visible = false;
    }

    /// <summary>释放宿主后丢弃 DPI 回调，临时预览的原生窗口不再存活。</summary>
    internal void Release()
    {
        if (_disposed) return;
        _disposed = true;
        _visible = false;
        var source = _source;
        _source = null;
        if (source != null)
        {
            source.DpiChanged -= OnDpiChanged;
            source.RootVisual = null;
            source.Dispose();
        }
    }

    /// <summary>明确禁止预览窗口接收鼠标命中及鼠标激活。</summary>
    private static IntPtr OnWindowMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // WM_NCHITTEST 返回 HTTRANSPARENT，WM_MOUSEACTIVATE 返回 MA_NOACTIVATE。
        if (msg == 0x0084) { handled = true; return new IntPtr(-1); }
        if (msg == 0x0021) { handled = true; return new IntPtr(3); }
        return IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hwnd, int command);
}

/// <summary>管理当前屏的整边提示和可自由移动的镜像。</summary>
internal sealed class DockDragPreview : IDisposable
{
    // 确认的原型使用约 100ms 的状态过渡。
    private static readonly Duration Transition = new(TimeSpan.FromMilliseconds(100));
    private readonly Canvas _guides = new();
    // 每条边一次创建提示线和居中标记，吸附变化时只更新受影响的元素。
    private readonly Dictionary<DockEdge, (Border Line, Border Marker)> _bands = new();
    private readonly DropShadowEffect _lineGlow;
    private readonly DropShadowEffect _outlineGlow;
    private readonly DockChrome _chrome = new();
    private readonly Grid _mirror;
    private readonly Border _outline = new();
    private readonly DockPreviewWindow _guideWindow;
    private readonly DockPreviewWindow _mirrorWindow;
    private string? _device;
    private DockEdge? _highlight;
    private bool _centered;
    private bool? _horizontal;
    private bool _snapped;
    private bool _disposed;

    /// <summary>将异步原生窗口定位异常反馈到当前拖动会话。</summary>
    internal event Action<Exception>? Failed;
#if DEBUG
    internal DockPreviewWindow[] AcceptanceLayers => new[] { _guideWindow, _mirrorWindow };
#endif

    internal DockDragPreview()
    {
        _mirror = new Grid();
        var glow = (Color)_mirror.FindResource("Color.Dock.SnapGlow");
        _lineGlow = new DropShadowEffect { Color = glow, BlurRadius = 15, ShadowDepth = 0 };
        _outlineGlow = new DropShadowEffect { Color = glow, BlurRadius = 18, ShadowDepth = 0 };
        _lineGlow.Freeze();
        _outlineGlow.Freeze();
        _mirror.Children.Add(_chrome);
        _outline.SetResourceReference(Border.CornerRadiusProperty, "Radius.Dock.Panel");
        _outline.SetResourceReference(Border.BorderBrushProperty, "Brush.Dock.Snap");
        _mirror.Children.Add(_outline);
        _guideWindow = new DockPreviewWindow(_guides);
        _mirrorWindow = new DockPreviewWindow(_mirror);
        _guideWindow.Failed += OnWindowFailed;
        _mirrorWindow.Failed += OnWindowFailed;
    }

    /// <summary>只在当前预览仍有效时转发失败消息。</summary>
    private void OnWindowFailed(Exception exception)
    {
        if (!_disposed) Failed?.Invoke(exception);
    }

    /// <summary>更新位置及状态；仅屏幕或候选变化时重绘提示。</summary>
    internal void Render(DockDragFrame frame, IReadOnlyList<ButtonConfig> buttons)
    {
        if (_disposed) return;
        if (frame.Screen == null)
        {
            _guideWindow.Hide();
            _device = null;
        }
        else
        {
            var device = frame.Screen.DeviceName;
            var highlighted = frame.Placement?.edge;
            bool centered = frame.Placement?.autoCenter == true;
            if (_device != device || _highlight != highlighted || _centered != centered)
            {
                bool newScreen = _device != device;
                if (newScreen)
                {
                    _guides.Children.Clear();
                    _bands.Clear();
                    var bounds = frame.Screen.Bounds;
                    double width = bounds.Width / frame.Layout.Scale, height = bounds.Height / frame.Layout.Scale;
                    double band = (double)_guides.FindResource("Size.Dock.Guide");
                    double mark = (double)_guides.FindResource("Size.Dock.CenterMark");
                    foreach (var edge in frame.AvailableEdges)
                    {
                        bool horizontal = edge == DockEdge.Top || edge == DockEdge.Bottom;
                        var line = new Border { Width = horizontal ? width : band, Height = horizontal ? band : height };
                        line.SetResourceReference(Border.BackgroundProperty, "Brush.Dock.Snap");
                        Canvas.SetLeft(line, edge == DockEdge.Right ? width - band : 0);
                        Canvas.SetTop(line, edge == DockEdge.Bottom ? height - band : 0);
                        _guides.Children.Add(line);

                        var marker = new Border { Width = mark, Height = mark, Visibility = Visibility.Hidden };
                        marker.SetResourceReference(Border.BackgroundProperty, "Brush.Dock.Snap");
                        Canvas.SetLeft(marker, horizontal ? (width - mark) / 2 : 0);
                        Canvas.SetTop(marker, horizontal ? 0 : (height - mark) / 2);
                        _guides.Children.Add(marker);
                        _bands.Add(edge, (line, marker));
                    }
                }

                foreach (var (edge, (line, marker)) in _bands)
                {
                    bool active = highlighted == edge;
                    if (newScreen || (_highlight == edge) != active)
                    {
                        // 只淡入局部线条，避免对整个透明屏幕做组透明度动画。
                        double from = newScreen ? 0 : line.Opacity;
                        double to = active ? 1 : 0.28;
                        line.Opacity = to;
                        line.Effect = active ? _lineGlow : null;
                        line.BeginAnimation(UIElement.OpacityProperty, SystemParameters.ClientAreaAnimation
                            ? new DoubleAnimation(from, to, Transition) { FillBehavior = FillBehavior.Stop }
                            : null);
                    }
                    if (active && centered)
                    {
                        double length = frame.Layout.ThicknessDip + (double)_guides.FindResource("Size.Dock.CenterExtension");
                        if (frame.Layout.Horizontal) marker.Height = length;
                        else marker.Width = length;
                        if (edge == DockEdge.Right) Canvas.SetLeft(marker, frame.Layout.Bounds.Width / frame.Layout.Scale - length);
                        if (edge == DockEdge.Bottom) Canvas.SetTop(marker, frame.Layout.Bounds.Height / frame.Layout.Scale - length);
                        marker.Visibility = Visibility.Visible;
                    }
                    else if (marker.Visibility == Visibility.Visible)
                        marker.Visibility = Visibility.Hidden;
                }
                _device = device;
                _highlight = highlighted;
                _centered = centered;
                if (newScreen) _guideWindow.Place(frame.Screen.Bounds, frame.Layout.Scale);
            }
        }

        _chrome.Apply(frame.Layout, buttons);
        bool snapped = frame.Placement != null;
        bool directionChanged = _horizontal.HasValue && _horizontal != frame.Layout.Horizontal;
        if (_horizontal == null || _snapped != snapped || directionChanged)
        {
            _horizontal = frame.Layout.Horizontal;
            _snapped = snapped;
            _outline.BorderThickness = snapped ? (Thickness)_outline.FindResource("Border.Dock.Snap") : new Thickness(0);
            _chrome.Panel.SetResourceReference(Border.BackgroundProperty, snapped ? "Brush.Dock.SnapFill" : "Brush.Dock.Surface");
            _outline.Effect = snapped ? _outlineGlow : null;
            double opacity = snapped ? 0.9 : 0.65;
            if (SystemParameters.ClientAreaAnimation && directionChanged)
                _mirror.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.25, opacity, Transition));
            else
            {
                _mirror.BeginAnimation(UIElement.OpacityProperty, null);
                _mirror.Opacity = opacity;
            }
        }
        _mirrorWindow.Place(frame.Rectangle, frame.Layout.Scale);
    }

    /// <summary>同步释放全部临时窗口。</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _guideWindow.Failed -= OnWindowFailed;
        _mirrorWindow.Failed -= OnWindowFailed;
        try { _mirrorWindow.Release(); }
        finally { _guideWindow.Release(); }
    }
}
