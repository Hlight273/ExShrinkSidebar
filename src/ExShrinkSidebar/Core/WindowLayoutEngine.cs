using ExShrinkSidebar.Models;
using ExShrinkSidebar.Platform;
using System.Drawing;
using System.Windows.Forms;

namespace ExShrinkSidebar.Core;

/// <summary>布局预览、桌面捕获和真实放置共用物理屏幕坐标，避免二次 DPI 换算。</summary>
internal static class WindowLayoutEngine
{
    /// <summary>将可用矩形限制在目标工作区内，保留指定最小尺寸。</summary>
    internal static Rectangle Clamp(Rectangle rect, Rectangle area)
    {
        int w = Math.Clamp(rect.Width, Math.Min(160, area.Width), area.Width);
        int h = Math.Clamp(rect.Height, Math.Min(100, area.Height), area.Height);
        return new(Math.Clamp(rect.X, area.Left, area.Right - w),
            Math.Clamp(rect.Y, area.Top, area.Bottom - h), w, h);
    }

    /// <summary>从工作区内的物理边界回写目标屏，保留单位，几何编辑退出最大化。</summary>
    internal static WindowLayout Store(WindowLayout source, Screen screen, Rectangle rect)
    {
        var area = screen.WorkingArea;
        rect = Clamp(rect, area);
        double w = source.Relative ? area.Width : 1, h = source.Relative ? area.Height : 1;
        return source with { Device = screen.DeviceName, X = (rect.X-area.X)/w, Y = (rect.Y-area.Y)/h,
            Width = rect.Width/w, Height = rect.Height/h, Maximized = false };
    }

    /// <summary>将新布局投影到指定屏。左右边分别取整，防止三等分留下缝隙。</summary>
    internal static Rectangle Resolve(WindowLayout layout, Screen screen)
    {
        var a = screen.WorkingArea;
        double w = layout.Relative ? a.Width : 1, h = layout.Relative ? a.Height : 1;
        if (!(layout.X >= 0 && layout.Y >= 0 && layout.Width > 0 && layout.Height > 0 &&
            (layout.X + layout.Width)*w < int.MaxValue && (layout.Y + layout.Height)*h < int.MaxValue))
            return Rectangle.Empty;
        int x = (int)Math.Round(layout.X*w), y = (int)Math.Round(layout.Y*h);
        return Clamp(new(a.Left + Math.Min(x,a.Width), a.Top + Math.Min(y,a.Height),
            (int)Math.Round((layout.X+layout.Width)*w)-x, (int)Math.Round((layout.Y+layout.Height)*h)-y),a);
    }

    /// <summary>缺屏时不迁移到其他设备。</summary>
    internal static Rectangle Target(WindowLayout layout)
    {
        var screen = Screen.AllScreens.FirstOrDefault(s => s.DeviceName == layout.Device);
        return screen == null ? Rectangle.Empty : Resolve(layout, screen);
    }
}
