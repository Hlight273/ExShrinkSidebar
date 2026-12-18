using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using ExShrinkSidebar.Script.Core;
using ExShrinkSidebar.Script.Utils;

public class DockManager
{
    private enum DockVisibilityState
    {
        Hidden,
        Shown,
        AnimatingToHidden,
        AnimatingToShown
    }

    private readonly Window window;
    private IntPtr hwnd = IntPtr.Zero;
    private bool paused = false;

    // 仅在显隐过渡期间订阅 WPF 的显示帧，避免 1ms 高优先级计时器挤占渲染。
    private bool isAnimating;
    private long previousFrameTimestamp;
    private double remainingAnimationMs;
    private int lastNativeLeft;
    private int lastNativeTop;
    private double screenScale = 1d;

    // 双缓冲变量：动画过程中只读写这些变量，绝不访问 window 属性
    private double animCurrentLeft;
    private double animCurrentTop;
    private double animTargetLeft;
    private double animTargetTop;
    private double cachedWidth;
    private double cachedHeight;
    private DockVisibilityState visibilityState = DockVisibilityState.Hidden;

    // 完整显隐的时长（毫秒），让位移分散在整个过渡期间。
    private const double AnimationDurationMs = 180;
    // 限制单帧推进的毫秒数，避免线程短暂阻塞后直接跳到终点。
    private const double MaxAnimationStepMs = 24;
    private const double HIDE_PADDING_DIP = 20;
    private const double EDGE_TRIGGER_DIP = 2;

    public DockManager(Window w)
    {
        window = w;
        RegisterTopmostEnforcement();
        InitializeWindowHandle();
        EnsureTopmost();

        Debug.WriteLine("DockManager 初始化");
#if DEBUG
        if (ExShrinkSidebar.UiAcceptance.Active) return;
#endif
        HookManager.MouseMoved += OnMouseMove;
        HookManager.Start();
    }

    /// <summary>手柄或菜单操作开始时停止动画，并保持 Dock 展开。</summary>
    public void Pause()
    {
        paused = true;
        StopAnimation();
        var layout = DockLayout.Calculate(ScreenHelper.GetScreen(DockState.CurrentScreenIndex),
            DockState.CurrentEdge, ConfigManager.Instance.Config.Active.buttons.Count);
        ApplyLayout(layout, true);
    }

    /// <summary>恢复鼠标显隐，并确保原生窗口仍处于置顶层级。</summary>
    public void Resume()
    {
        paused = false;
        EnsureTopmostWhenVisible();
    }

    /// <summary>当前实际物理矩形用于保留手柄抓取偏移。</summary>
    internal System.Drawing.Rectangle PhysicalBounds
    {
        get
        {
            var rect = GetWindowBounds();
            return System.Drawing.Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
        }
    }

    internal bool IsAnimating => isAnimating;

    internal bool IsShown => visibilityState != DockVisibilityState.Hidden &&
        visibilityState != DockVisibilityState.AnimatingToHidden;

    private void RegisterTopmostEnforcement()
    {
        window.SourceInitialized += OnSourceInitialized;
        window.Deactivated += OnWindowDeactivated;
        window.DpiChanged += OnWindowDpiChanged;
    }

    private void UnregisterTopmostEnforcement()
    {
        window.SourceInitialized -= OnSourceInitialized;
        window.Deactivated -= OnWindowDeactivated;
        window.DpiChanged -= OnWindowDpiChanged;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        InitializeWindowHandle();
        EnsureTopmost();
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        // 窗口失焦后不抢占焦点，在当前消息处理完成后恢复原生置顶层级。
        window.Dispatcher.BeginInvoke(
            DispatcherPriority.ApplicationIdle,
            new Action(EnsureTopmostWhenVisible));
    }

    /// <summary>系统 DPI 变化后刷新当前停靠屏的触发距离比例。</summary>
    private void OnWindowDpiChanged(object sender, System.Windows.DpiChangedEventArgs e)
    {
        if (ScreenHelper.IsValidScreenIndex(DockState.CurrentScreenIndex))
            screenScale = GetScreenScale(ScreenHelper.GetBounds(DockState.CurrentScreenIndex));
    }

    private void InitializeWindowHandle()
    {
        if (hwnd == IntPtr.Zero)
        {
            hwnd = new WindowInteropHelper(window).Handle;
        }
    }

    private void EnsureTopmostWhenVisible()
    {
        if (window.IsVisible)
        {
            EnsureTopmost();
        }
    }

    private void EnsureTopmost()
    {
        window.Topmost = true;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0,
            SWP_TOPMOST_FLAGS);
    }

    private double HiddenOffset
    {
        // 缓存尺寸使用物理像素，与鼠标 Hook 和 Screen.Bounds 保持同一坐标系。
        get => (DockState.curDockOrientation == DockOrientation.Vertical) ? cachedWidth : cachedHeight;
    }

    internal static double GetScreenScale(System.Drawing.Rectangle bounds)
    {
        try
        {
            var monitor = MonitorFromPoint(new POINT
            {
                X = bounds.Left + bounds.Width / 2,
                Y = bounds.Top + bounds.Height / 2
            }, MONITOR_DEFAULTTONEAREST);

            if (monitor != IntPtr.Zero && GetDpiForMonitor(monitor, MDT_EFFECTIVE_DPI, out var dpiX, out _) == 0)
            {
                return dpiX / 96d;
            }
        }
        catch (DllNotFoundException)
        {
            // Windows 8.0 及以下没有 Shcore.dll，按 100% 缩放回退。
        }

        return 1d;
    }

    private RECT GetWindowBounds()
    {
        GetWindowRect(hwnd, out var bounds);
        return bounds;
    }

    private void ApplyNativePosition(double left, double top, double width, double height)
    {
        lastNativeLeft = (int)Math.Round(left);
        lastNativeTop = (int)Math.Round(top);
        SetWindowPos(hwnd, HWND_TOPMOST, lastNativeLeft, lastNativeTop,
            Math.Max(1, (int)Math.Round(width)), Math.Max(1, (int)Math.Round(height)),
            SWP_TOPMOST_POSITION_FLAGS);
    }

    /// <summary>动画每帧仅移动物理位置，尺寸和置顶层级已由布局和显示入口设置。</summary>
    private void MoveNativeWindow(double left, double top)
    {
        int x = (int)Math.Round(left);
        int y = (int)Math.Round(top);
        if (x == lastNativeLeft && y == lastNativeTop) return;
        if (SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, SWP_ANIMATION_FLAGS))
        {
            lastNativeLeft = x;
            lastNativeTop = y;
        }
    }

    private void SyncWpfBoundsFromNative(double left, double top)
    {
        var transform = PresentationSource.FromVisual(window)?.CompositionTarget?.TransformFromDevice;
        if (transform == null)
        {
            return;
        }

        var logicalTopLeft = transform.Value.Transform(new System.Windows.Point(left, top));
        var logicalSize = transform.Value.Transform(new Vector(cachedWidth, cachedHeight));
        window.Left = logicalTopLeft.X;
        window.Top = logicalTopLeft.Y;
        window.Width = logicalSize.X;
        window.Height = logicalSize.Y;
    }

    private void ScheduleWpfBoundsSync()
    {
        window.Dispatcher.BeginInvoke(
            DispatcherPriority.Render,
            new Action(() =>
            {
                if (hwnd == IntPtr.Zero || isAnimating) return;
                var current = GetWindowBounds();
                SyncWpfBoundsFromNative(current.Left, current.Top);
            }));
    }

    private void EnsureCachedSize()
    {
        if (cachedWidth <= 0)
        {
            var bounds = GetWindowBounds();
            cachedWidth = bounds.Right - bounds.Left;
        }

        if (cachedHeight <= 0)
        {
            var bounds = GetWindowBounds();
            cachedHeight = bounds.Bottom - bounds.Top;
        }
    }

    /// <summary>按共同布局计算立即定位，保留当前显隐状态。</summary>
    internal void ApplyLayout(DockLayout layout, bool shown, bool preserveAnimation = false)
    {
        screenScale = layout.Scale;
        var placement = DockState.Model.placement;
        var rect = layout.GetRectangle(placement is { autoCenter: not true } ? placement.offsetDip : null);
        cachedWidth = rect.Width;
        cachedHeight = rect.Height;
        int left = rect.Left, top = rect.Top;

        // 方案刷新只改变沿边长度和起点，继续当前显隐动画，避免刷新时突然跳到终点。
        if (preserveAnimation && isAnimating)
        {
            if (layout.Horizontal)
            {
                animCurrentLeft = animTargetLeft = left;
                top = (int)Math.Round(animCurrentTop);
            }
            else
            {
                animCurrentTop = animTargetTop = top;
                left = (int)Math.Round(animCurrentLeft);
            }
            ApplyNativePosition(left, top, cachedWidth, cachedHeight);
            return;
        }
        StopAnimation();

        if (!shown)
        {
            switch (layout.Edge)
            {
                case DockEdge.Top: top -= rect.Height; break;
                case DockEdge.Bottom: top += rect.Height; break;
                case DockEdge.Left: left -= rect.Width; break;
                case DockEdge.Right: left += rect.Width; break;
            }
        }

        animCurrentLeft = animTargetLeft = left;
        animCurrentTop = animTargetTop = top;
        visibilityState = shown ? DockVisibilityState.Shown : DockVisibilityState.Hidden;
        ApplyNativePosition(left, top, cachedWidth, cachedHeight);
        ScheduleWpfBoundsSync();
    }

    private void OnMouseMove(int x, int y)
    {
        if (paused || hwnd == IntPtr.Zero || !ScreenHelper.IsValidScreenIndex(DockState.CurrentScreenIndex)) return;

        if (!ScreenHelper.IsPointOnScreen(x, y, DockState.CurrentScreenIndex))
        {
            HideDock();
            return;
        }

        var bound = ScreenHelper.GetBounds(DockState.CurrentScreenIndex);
        var offset = HiddenOffset + HIDE_PADDING_DIP * screenScale;
        var trigger = EDGE_TRIGGER_DIP * screenScale;

        switch (DockState.CurrentEdge)
        {
            case DockEdge.Top:
                if (y <= bound.Top + trigger) ShowDock();
                else if (y > bound.Top + offset) HideDock();
                break;
            case DockEdge.Bottom:
                if (y >= bound.Bottom - trigger) ShowDock();
                else if (y < bound.Bottom - offset) HideDock();
                break;
            case DockEdge.Left:
                if (x <= bound.Left + trigger) ShowDock();
                else if (x > bound.Left + offset) HideDock();
                break;
            case DockEdge.Right:
                if (x >= bound.Right - trigger) ShowDock();
                else if (x < bound.Right - offset) HideDock();
                break;
        }
    }

    public void ShowDock()
    {
        if (visibilityState == DockVisibilityState.Shown || visibilityState == DockVisibilityState.AnimatingToShown)
            return;

        EnsureTopmost();
        EnsureCachedSize();
        var bound = ScreenHelper.GetBounds(DockState.CurrentScreenIndex);

        // 每次显隐都以窗口当前物理位置为基准，避免拖拽后回弹到旧缓存坐标。
        var currentBounds = GetWindowBounds();
        animCurrentLeft = lastNativeLeft = currentBounds.Left;
        animCurrentTop = lastNativeTop = currentBounds.Top;

        // 2. 计算目标位置
        animTargetLeft = animCurrentLeft;
        animTargetTop = animCurrentTop;

        switch (DockState.CurrentEdge)
        {
            case DockEdge.Top: animTargetTop = bound.Top; break;
            case DockEdge.Bottom: animTargetTop = bound.Bottom - cachedHeight; break;
            case DockEdge.Left: animTargetLeft = bound.Left; break;
            case DockEdge.Right: animTargetLeft = bound.Right - cachedWidth; break;
        }
        visibilityState = DockVisibilityState.AnimatingToShown;
        Debug.WriteLine("show:"+cachedHeight+ " " + cachedWidth);
        StartAnimation();
    }

    public void HideDock()
    {
        if (visibilityState == DockVisibilityState.Hidden || visibilityState == DockVisibilityState.AnimatingToHidden)
            return;

        EnsureCachedSize();
        var bound = ScreenHelper.GetBounds(DockState.CurrentScreenIndex);

        // 每次显隐都以窗口当前物理位置为基准，避免拖拽后回弹到旧缓存坐标。
        var currentBounds = GetWindowBounds();
        animCurrentLeft = lastNativeLeft = currentBounds.Left;
        animCurrentTop = lastNativeTop = currentBounds.Top;

        // 2. 计算目标位置
        animTargetLeft = animCurrentLeft;
        animTargetTop = animCurrentTop;

        switch (DockState.CurrentEdge)
        {
            case DockEdge.Top: animTargetTop = bound.Top - cachedHeight; break;
            case DockEdge.Bottom: animTargetTop = bound.Bottom; break;
            case DockEdge.Left: animTargetLeft = bound.Left - cachedWidth; break;
            case DockEdge.Right: animTargetLeft = bound.Right; break;
        }
        visibilityState = DockVisibilityState.AnimatingToHidden;

        StartAnimation();
        Debug.WriteLine("hide w d:" + cachedWidth + " " + cachedHeight);
    }

    /// <summary>显隐开始或反向时以当前原生位置为起点，按实际显示帧更新。</summary>
    private void StartAnimation()
    {
        // 二次缓出时剩余距离与剩余时间的平方成正比，反向短行程不必再走完整时长。
        double distance = Math.Max(Math.Abs(animTargetLeft - animCurrentLeft), Math.Abs(animTargetTop - animCurrentTop));
        remainingAnimationMs = AnimationDurationMs * Math.Sqrt(Math.Min(1, distance / Math.Max(1, HiddenOffset)));
        previousFrameTimestamp = Stopwatch.GetTimestamp();
        if (isAnimating) return;
        isAnimating = true;
        CompositionTarget.Rendering += OnAnimationFrame;
    }

    /// <summary>完成、暂停或关闭时都取消显示帧订阅，避免隐藏后仍持续渲染。</summary>
    private void StopAnimation()
    {
        if (!isAnimating) return;
        isAnimating = false;
        CompositionTarget.Rendering -= OnAnimationFrame;
    }

    /// <summary>按实际帧间隔缓动，跳过重复的整数像素位置并在终点同步 WPF。</summary>
    private void OnAnimationFrame(object? sender, EventArgs e)
    {
        if (!isAnimating || hwnd == IntPtr.Zero) return;
        long now = Stopwatch.GetTimestamp();
        double elapsed = Stopwatch.GetElapsedTime(previousFrameTimestamp, now).TotalMilliseconds;
        previousFrameTimestamp = now;
        // 用剩余时间的比例求本帧位移，沿边坐标在方案刷新后仍以最新布局为准。
        double before = remainingAnimationMs;
        remainingAnimationMs = Math.Max(0, before - Math.Min(elapsed, MaxAnimationStepMs));
        double ratio = before > 0 ? remainingAnimationMs / before : 0;
        double factor = 1 - ratio * ratio;

        animCurrentLeft += (animTargetLeft - animCurrentLeft) * factor;
        animCurrentTop += (animTargetTop - animCurrentTop) * factor;

        if (Math.Abs(animCurrentLeft - animTargetLeft) < 1.0 &&
            Math.Abs(animCurrentTop - animTargetTop) < 1.0)
        {
            animCurrentLeft = animTargetLeft;
            animCurrentTop = animTargetTop;
            MoveNativeWindow(animTargetLeft, animTargetTop);
            visibilityState = visibilityState == DockVisibilityState.AnimatingToShown
                ? DockVisibilityState.Shown : DockVisibilityState.Hidden;
            StopAnimation();
            ScheduleWpfBoundsSync();
            return;
        }
        MoveNativeWindow(animCurrentLeft, animCurrentTop);
    }

    public void Cleanup()
    {
        StopAnimation();
        hwnd = IntPtr.Zero;
        HookManager.MouseMoved -= OnMouseMove;
        HookManager.Stop();
        UnregisterTopmostEnforcement();
    }

    #region Win32 API
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
        int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

    [DllImport("Shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr hmonitor, uint dpiType, out uint dpiX, out uint dpiY);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    // 显隐帧只移动窗口，不重复调整窗口层级。
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_NOOWNERZORDER = 0x0200;
    private const uint SWP_NOSENDCHANGING = 0x0400; // 防止 WPF 收到多余的移动消息
    private const uint SWP_TOPMOST_FLAGS = SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER;
    private const uint SWP_TOPMOST_POSITION_FLAGS = SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_NOSENDCHANGING;
    private const uint SWP_ANIMATION_FLAGS = SWP_NOSIZE | SWP_NOZORDER | SWP_TOPMOST_POSITION_FLAGS;
    private const uint MONITOR_DEFAULTTONEAREST = 2;
    private const uint MDT_EFFECTIVE_DPI = 0;
    #endregion
}
