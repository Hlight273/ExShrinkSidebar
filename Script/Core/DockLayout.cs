using System.Drawing;
using System.Windows;
using ExShrinkSidebar.Script.Utils;
using ExShrinkSidebar.Script.Model;
using Application = System.Windows.Application;

namespace ExShrinkSidebar.Script.Core;

/// <summary>同一目标屏幕的正式窗口和预览共用的容量、尺寸及物理落点。</summary>
internal sealed record DockLayout(Rectangle Bounds, DockEdge Edge, double Scale, int Capacity, int Count,
    double LengthDip, double ThicknessDip)
{
    // 屏幕方向长度最多使用 90%，保证边缘两端仍有空间。
    private const double LengthRatio = 0.9;
    // 空方案仍预留五个用户入口。
    private const int MinimumSlots = 5;

    internal bool Horizontal => Edge == DockEdge.Top || Edge == DockEdge.Bottom;
    internal double SpanDip => (Horizontal ? Bounds.Width : Bounds.Height) / Scale;
    internal double CenterOffsetDip => Math.Max(0, (SpanDip - LengthDip) / 2);

    /// <summary>从实际共享资源读取控件开销，避免方向或 DPI 变化造成容量偏差。</summary>
    internal static DockLayout Calculate(Screen screen, DockEdge edge, int buttonCount, double? sessionScale = null)
    {
        double scale = sessionScale ?? DockManager.GetScreenScale(screen.Bounds);
        bool horizontal = edge == DockEdge.Top || edge == DockEdge.Bottom;
        double span = (horizontal ? screen.Bounds.Width : screen.Bounds.Height) / scale;
        var padding = (Thickness)Application.Current.FindResource("Padding.Dock.Panel");
        var margin = (Thickness)Application.Current.FindResource("Margin.Dock.Entry");
        double tile = (double)Application.Current.FindResource("Size.Dock.Entry");
        double grip = (double)Application.Current.FindResource("Size.Dock.Handle");
        double footprint = tile + (horizontal ? margin.Left + margin.Right : margin.Top + margin.Bottom);
        double fixedCost = grip * 2 + footprint + (horizontal ? padding.Left + padding.Right : padding.Top + padding.Bottom);
        double budget = span * LengthRatio;
        int capacity = Math.Max(0, (int)Math.Floor((budget - fixedCost) / footprint));
        int count = Math.Min(capacity, buttonCount);
        double length = Math.Min(budget, fixedCost + Math.Max(MinimumSlots, count) * footprint);
        double thickness = Math.Min((horizontal ? screen.Bounds.Height : screen.Bounds.Width) / scale,
            tile + (horizontal ? margin.Top + margin.Bottom + padding.Top + padding.Bottom :
                margin.Left + margin.Right + padding.Left + padding.Right));
        return new DockLayout(screen.Bounds, edge, scale, capacity, count, length, thickness);
    }

    /// <summary>以目标屏幕相对 DIP 起点限位，最终物理像素只取整一次。</summary>
    internal Rectangle GetRectangle(double? offsetDip)
    {
        double offset = Math.Clamp(offsetDip ?? CenterOffsetDip, 0, Math.Max(0, SpanDip - LengthDip));
        double width = (Horizontal ? LengthDip : ThicknessDip) * Scale;
        double height = (Horizontal ? ThicknessDip : LengthDip) * Scale;
        double x = Horizontal ? Bounds.Left + offset * Scale : Edge == DockEdge.Right ? Bounds.Right - width : Bounds.Left;
        double y = !Horizontal ? Bounds.Top + offset * Scale : Edge == DockEdge.Bottom ? Bounds.Bottom - height : Bounds.Top;
        return new Rectangle((int)Math.Round(x), (int)Math.Round(y), Math.Max(1, (int)Math.Round(width)), Math.Max(1, (int)Math.Round(height)));
    }
}
