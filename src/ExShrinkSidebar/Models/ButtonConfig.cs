using ExShrinkSidebar.Asset.Properties;
using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ExShrinkSidebar.Models
{
    public class AppConfig
    {
        /// <summary>多方案配置使用版本 2。</summary>
        public int version { get; set; } = 2;
        /// <summary>正式配置表示生效项，工作副本表示待提交的选择。</summary>
        public Guid activeProfileId { get; set; }
        /// <summary>按用户指定顺序存储的全部方案。</summary>
        public List<ConfigProfile> profiles { get; set; } = [];

        /// <summary>所有方案共用的停靠位置；空值表示默认居中。</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public DockPlacement? dockPlacement { get; set; }

        /// <summary>规范化后必有且仅有一个活动方案。</summary>
        [JsonIgnore]
        public ConfigProfile Active => profiles.First(p => p.id == activeProfileId);
    }

    /// <summary>使用显示器设备名和逻辑坐标，避免显示器枚举顺序或缩放变化造成偏移。</summary>
    /// <param name="device">目标显示器设备名。</param>
    /// <param name="edge">目标可用边缘。</param>
    /// <param name="offsetDip">沿边起点相对于目标屏幕的非负 DIP 偏移。</param>
    /// <param name="autoCenter">为 true 时随布局尺寸重新居中；旧记录默认为手动偏移。</param>
    public sealed record DockPlacement(string device, DockEdge edge, double offsetDip, bool? autoCenter = false);

    /// <summary>具有稳定标识和独立动作树的配置方案。</summary>
    public sealed class ConfigProfile
    {
        /// <summary>重命名和重排时保持不变的标识。</summary>
        public Guid id { get; set; } = Guid.NewGuid();
        /// <summary>去除首尾空白后唯一的显示名。</summary>
        public string name { get; set; } = string.Empty;
        /// <summary>根节点顺序决定此方案的展示顺序。</summary>
        public List<ButtonConfig> buttons { get; set; } = new List<ButtonConfig>();
    }

    public class ButtonConfig
    {
        public long id { get; set; }
        public string name { get; set; } = string.Empty;
        public string icon { get; set; } = string.Empty;
        /// <summary>
        /// 仅为旧配置保留的兼容字段；不参与显示、排序、去重或规范化。
        /// </summary>
        public int dockDisplayOrder { get; set; }

        public ExConfigType configType { get; set; }
        public List<ButtonConfig> logicChain { get; set; } = new List<ButtonConfig>();
        public ButtonConfigNodeArg arg { get; set; } = new ButtonConfigNodeArg();
        /// <summary>仅桌面布局根动作持有，普通动作不写此字段。</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public DesktopLayoutConfig? desktopLayout { get; set; }

        [JsonIgnore]
        public bool useChainLogic { get => configType == ExConfigType.Combine; }
        [JsonIgnore]
        public ButtonConfig? Parent { get; set; }
        [JsonIgnore]
        public bool IsExpanded { get; set; } = true;
    }

    public class ButtonConfigNodeArg
    {
        public string path { get; set; } = string.Empty;
        public string script { get; set; } = string.Empty;
        public string arguments { get; set; } = string.Empty;
        public ExWindowCorner? windowCorner { get; set; }
        public int windowWidth { get; set; }
        public int windowHeight { get; set; }
    }

    public enum ExConfigType
    {
        [Description("ExConfigType_Combine")]
        Combine = 0,
        [Description("ExConfigType_OpenFolder")]
        OpenFolder,
        [Description("ExConfigType_Execute")]
        Execute,
        [Description("ExConfigType_Notepad")]
        Notepad,
        /// <summary>仅作为根动作，数值 4 留给已废弃的实验类型。</summary>
        [Description("ExConfigType_DesktopLayout")]
        DesktopLayout = 5,
    }

    public enum ExWindowCorner
    {
        TopLeft = 0,
        TopRight = 1,
        BottomLeft = 2,
        BottomRight = 3
    }

    public static class ButtonConfigDefine
    {
        public static readonly Dictionary<ExConfigType, string> TypeIconMap = new Dictionary<ExConfigType, string>
        {
            { ExConfigType.OpenFolder, "folder.ico" },
            { ExConfigType.Execute, "terminal.ico" },
            { ExConfigType.DesktopLayout, "workspace.ico" },
            { ExConfigType.Notepad, "notepad.ico" },
            { ExConfigType.Combine, "combine.ico" }
        };
    }
}
