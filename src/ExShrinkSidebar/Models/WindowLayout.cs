namespace ExShrinkSidebar.Models;

/// <summary>与声明配置分离的顶层窗口复用策略。</summary>
public enum ReuseMode
{
    /// <summary>匹配失败才启动。</summary>
    PreferExisting,
    /// <summary>始终请求新实例，单实例转发不授予新建权限。</summary>
    New,
    /// <summary>未匹配时跳过。</summary>
    ExistingOnly
}

/// <summary>被互斥的布局如何释放桌面空间。</summary>
public enum CollapsePolicy
{
    /// <summary>沿用该布局的手动收起方式。</summary>
    Follow,
    /// <summary>保留任务栏入口。</summary>
    Minimize,
    /// <summary>记录恢复信息后隐藏。</summary>
    Hide
}

/// <summary>根级桌面布局，分组标识在所有配置方案间共享。</summary>
public sealed record DesktopLayoutConfig
{
    /// <summary>按启动和模板分配顺序保存，不属于动作树。</summary>
    public List<DesktopWindowConfig> Windows { get; set; } = [];
    /// <summary>再次点击是否收起。</summary>
    public bool Toggle { get; set; } = true;
    /// <summary>再次点击时隐藏而非最小化。</summary>
    public bool Hide { get; set; }
    /// <summary>是否参与组间切换。</summary>
    public bool Exclusive { get; set; }
    /// <summary>全局组键，默认组使用固定标识。</summary>
    public string Group { get; set; } = "default";
    /// <summary>本项被其他成员替代时的处理方式。</summary>
    public CollapsePolicy Policy { get; set; }
    /// <summary>恢复是否重新应用布局。</summary>
    public bool Reapply { get; set; }
}

/// <summary>布局内部的应用或目录窗口；标识仅用于定位窗口，不占用动作编号。</summary>
public sealed record DesktopWindowConfig
{
    /// <summary>在布局内稳定，复制时重新生成。</summary>
    public Guid Id { get; set; } = Guid.NewGuid();
    /// <summary>列表和画布共用的显示名。</summary>
    public string Name { get; set; } = "";
    /// <summary>为真表示目录，否则为应用。</summary>
    public bool Folder { get; set; }
    /// <summary>完整目录或可执行文件路径。</summary>
    public string Path { get; set; } = "";
    /// <summary>仅应用启动使用。</summary>
    public string Arguments { get; set; } = "";
    /// <summary>身份与复用约束。</summary>
    public WindowRules Rules { get; set; } = new();
    /// <summary>所有窗口都必须具有排布目标。</summary>
    public WindowLayout Layout { get; set; } = new();
}

/// <summary>窗口识别与复用条件，空条件不限制候选。</summary>
public sealed record WindowRules
{
    /// <summary>启动工作目录。</summary>
    public string Directory { get; set; } = "";
    /// <summary>标题包含的文本。</summary>
    public string Title { get; set; } = "";
    /// <summary>精确匹配的窗口类。</summary>
    public string ClassName { get; set; } = "";
    /// <summary>复用策略。</summary>
    public ReuseMode Reuse { get; set; }
    /// <summary>是否要求标题完全匹配，默认按包含匹配。</summary>
    public bool ExactTitle { get; set; }
    /// <summary>非空且相同才允许跨布局共享。</summary>
    public string Share { get; set; } = "";
}

/// <summary>相对工作区的正常矩形；比例使用 0 到 1 的分数，像素为物理像素。</summary>
public sealed record WindowLayout
{
    /// <summary>目标屏设备名。</summary>
    public string Device { get; set; } = "";
    /// <summary>位置和尺寸统一使用比例。</summary>
    public bool Relative { get; set; }
    /// <summary>相对左边的距离。</summary>
    public double X { get; set; }
    /// <summary>相对上边的距离。</summary>
    public double Y { get; set; }
    /// <summary>正常宽度。</summary>
    public double Width { get; set; }
    /// <summary>正常高度。</summary>
    public double Height { get; set; }
    /// <summary>定位正常矩形后是否最大化。</summary>
    public bool Maximized { get; set; }
}
