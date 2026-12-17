using System.Text.Json.Serialization;

namespace ExShrinkSidebar.Script.Model;

/// <summary>版本限定格式，标识限定内置资源，颜色表仅包含基线语义键。</summary>
internal sealed record ThemeConfig(
    [property: JsonPropertyName("version")] int Version,
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("colors")] Dictionary<string, string> Colors);
