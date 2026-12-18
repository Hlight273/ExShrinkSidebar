using System.Drawing;
using ExShrinkSidebar.Script.Model;
using ExShrinkSidebar.Script.Utils;

namespace ExShrinkSidebar.Script.Core;

/// <summary>拖动期间持有临时候选，不更改正式停靠状态。</summary>
internal sealed class DockDragSession
{
    // 可用边的进入、退出和四角竞争距离，单位均为目标屏 DIP。
    private const double EnterDistance = 80;
    private const double LeaveDistance = 104;
    private const double CornerAdvantage = 16;
    // 居中吸附的进入及退出距离。
    private const double CenterEnter = 12;
    private const double CenterLeave = 20;

    private readonly string _device;
    private readonly DockEdge _edge;
    private readonly DockLayout _originLayout;
    private readonly Point _grab;
    private readonly Rectangle _origin;
    private string? _candidateDevice;
    private DockEdge? _candidateEdge;
    private bool _centered;
    private readonly Dictionary<string, (Rectangle Bounds, double Scale)> _screens = Screen.AllScreens
        .ToDictionary(screen => screen.DeviceName, screen => (screen.Bounds, DockManager.GetScreenScale(screen.Bounds)));

    /// <summary>显示器拓扑发生变化后原候选已不再可靠，取消当前操作。</summary>
    internal bool IsTopologyCurrent => Screen.AllScreens.Length == _screens.Count &&
        Screen.AllScreens.All(screen => _screens.TryGetValue(screen.DeviceName, out var geometry) &&
            geometry.Bounds == screen.Bounds && geometry.Scale == DockManager.GetScreenScale(screen.Bounds));

    internal DockDragSession(Screen screen, DockLayout layout, Rectangle origin, Point cursor)
    {
        _device = screen.DeviceName;
        _edge = layout.Edge;
        _originLayout = layout;
        _origin = origin;
        _grab = new Point(cursor.X - origin.Left, cursor.Y - origin.Top);
        _candidateDevice = _device;
        _candidateEdge = _edge;
        _centered = DockState.Model.placement?.autoCenter ?? true;
    }

    /// <summary>计算指针所在屏的可用边、候选和镜像物理矩形。</summary>
    internal DockDragFrame Update(Point cursor, int buttonCount)
    {
        var screens = Screen.AllScreens;
        int index = Array.FindIndex(screens, screen => screen.Bounds.Contains(cursor));
        if (index < 0)
        {
            _candidateDevice = null;
            _candidateEdge = null;
            return new DockDragFrame(null, [], null, _originLayout,
                new Rectangle(cursor.X - _grab.X, cursor.Y - _grab.Y, _origin.Width, _origin.Height));
        }

        var target = screens[index];
        var bounds = target.Bounds;
        double scale = DockManager.GetScreenScale(bounds);
        if (_candidateDevice != target.DeviceName)
        {
            _candidateEdge = null;
            _centered = false;
            _candidateDevice = target.DeviceName;
        }

        var available = Enum.GetValues<DockEdge>().Where(edge => !ScreenHelper.IsEdgeConnected(index, edge)).ToArray();
        var distances = new Dictionary<DockEdge, double>
        {
            [DockEdge.Top] = (cursor.Y - bounds.Top) / scale,
            [DockEdge.Bottom] = (bounds.Bottom - cursor.Y) / scale,
            [DockEdge.Left] = (cursor.X - bounds.Left) / scale,
            [DockEdge.Right] = (bounds.Right - cursor.X) / scale
        };
        var entering = available.Where(edge => distances[edge] <= EnterDistance)
            .OrderBy(edge => distances[edge]).ThenBy(edge => edge == _edge ? 0 : 1).ThenBy(edge => edge)
            .Select(edge => (DockEdge?)edge).FirstOrDefault();
        DockEdge? selected = entering;

        // 当前边在退出范围内继续保持，只有显著更近的可进入边才能抢占。
        if (_candidateEdge is { } previous && available.Contains(previous) && distances[previous] <= LeaveDistance &&
            (entering == null || distances[previous] - distances[entering.Value] <= CornerAdvantage))
            selected = previous;

        if (selected == null)
        {
            _candidateEdge = null;
            _centered = false;
            // 无候选时使用目标缩放及原方向，自由镜像保持原抓取比例。
            var free = DockLayout.Calculate(target, _edge, buttonCount);
            var size = free.GetRectangle(null).Size;
            int x = cursor.X - (int)Math.Round(_grab.X * size.Width / (double)_origin.Width);
            int y = cursor.Y - (int)Math.Round(_grab.Y * size.Height / (double)_origin.Height);
            return new DockDragFrame(target, available, null, free, new Rectangle(x, y, size.Width, size.Height));
        }

        var layout = DockLayout.Calculate(target, selected.Value, buttonCount);
        double pointer = layout.Horizontal ? cursor.X - bounds.Left : cursor.Y - bounds.Top;
        bool sameOrigin = target.DeviceName == _device && selected == _edge;
        double grabDip = sameOrigin ? (layout.Horizontal ? _grab.X : _grab.Y) / scale : layout.LengthDip / 2;
        double rawStart = pointer / scale - grabDip;
        double threshold = _candidateEdge == selected && _centered ? CenterLeave : CenterEnter;
        _centered = Math.Abs(rawStart - layout.CenterOffsetDip) <= threshold;
        _candidateEdge = selected;

        double offset = _centered ? layout.CenterOffsetDip :
            Math.Clamp(rawStart, 0, Math.Max(0, layout.SpanDip - layout.LengthDip));
        var placement = new DockPlacement(target.DeviceName, selected.Value, offset, _centered);
        return new DockDragFrame(target, available, placement, layout, layout.GetRectangle(offset));
    }
}

/// <summary>一帧拖动结果，屏幕为空时仅绘制自由镜像。</summary>
internal sealed record DockDragFrame(Screen? Screen, IReadOnlyList<DockEdge> AvailableEdges,
    DockPlacement? Placement, DockLayout Layout, Rectangle Rectangle);
