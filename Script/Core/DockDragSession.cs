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
    // 同一会话内屏幕几何不变；布局按实际访问的屏幕、边缘和按钮数量惰性计算。
    private readonly Screen[] _monitors = Screen.AllScreens;
    private readonly Dictionary<string, (Rectangle Bounds, double Scale, DockEdge[] Available)> _screens = new();
    private readonly Dictionary<(string Device, DockEdge Edge, int Count), DockLayout> _layouts = new();

    /// <summary>显示器拓扑发生变化后原候选已不再可靠，取消当前操作。</summary>
    internal bool IsTopologyCurrent => Screen.AllScreens.Length == _screens.Count &&
        Screen.AllScreens.All(screen => _screens.TryGetValue(screen.DeviceName, out var geometry) &&
            geometry.Bounds == screen.Bounds && geometry.Scale == DockManager.GetScreenScale(screen.Bounds));

    internal DockDragSession(Screen screen, DockLayout layout, Rectangle origin, Point cursor)
    {
        for (int index = 0; index < _monitors.Length; index++)
        {
            var monitor = _monitors[index];
            var available = Enum.GetValues<DockEdge>().Where(edge => !ScreenHelper.IsEdgeConnected(index, edge)).ToArray();
            _screens.Add(monitor.DeviceName, (monitor.Bounds, DockManager.GetScreenScale(monitor.Bounds), available));
        }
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
        Screen? target = null;
        foreach (var monitor in _monitors)
        {
            if (!monitor.Bounds.Contains(cursor)) continue;
            target = monitor;
            break;
        }
        if (target == null)
        {
            _candidateDevice = null;
            _candidateEdge = null;
            return new DockDragFrame(null, [], null, _originLayout,
                new Rectangle(cursor.X - _grab.X, cursor.Y - _grab.Y, _origin.Width, _origin.Height));
        }

        var (bounds, scale, available) = _screens[target.DeviceName];
        if (_candidateDevice != target.DeviceName)
        {
            _candidateEdge = null;
            _centered = false;
            _candidateDevice = target.DeviceName;
        }

        // 可用边按枚举顺序排列；距离相等时原边优先，其余保持首次命中顺序。
        DockEdge? entering = null;
        double nearest = EnterDistance;
        double previousDistance = double.PositiveInfinity;
        foreach (var edge in available)
        {
            double distance = (edge switch
            {
                DockEdge.Top => cursor.Y - bounds.Top,
                DockEdge.Bottom => bounds.Bottom - cursor.Y,
                DockEdge.Left => cursor.X - bounds.Left,
                _ => bounds.Right - cursor.X
            }) / scale;
            if (edge == _candidateEdge) previousDistance = distance;
            if (distance < nearest || (distance == nearest && (entering == null || edge == _edge)))
            {
                nearest = distance;
                entering = edge;
            }
        }
        DockEdge? selected = entering;

        // 当前边在退出范围内继续保持，只有显著更近的可进入边才能抢占。
        if (_candidateEdge is { } previous && previousDistance <= LeaveDistance &&
            (entering == null || previousDistance - nearest <= CornerAdvantage))
            selected = previous;

        var key = (target.DeviceName, selected ?? _edge, buttonCount);
        if (!_layouts.TryGetValue(key, out var layout))
        {
            layout = DockLayout.Calculate(target, selected ?? _edge, buttonCount, scale);
            _layouts.Add(key, layout);
        }

        if (selected == null)
        {
            _candidateEdge = null;
            _centered = false;
            // 无候选时使用目标缩放及原方向，自由镜像保持原抓取比例。
            var size = layout.GetRectangle(null).Size;
            int x = cursor.X - (int)Math.Round(_grab.X * size.Width / (double)_origin.Width);
            int y = cursor.Y - (int)Math.Round(_grab.Y * size.Height / (double)_origin.Height);
            return new DockDragFrame(target, available, null, layout, new Rectangle(x, y, size.Width, size.Height));
        }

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
