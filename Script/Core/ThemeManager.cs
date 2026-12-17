using ExShrinkSidebar.Script.Localization;
using ExShrinkSidebar.Script.Model;
using ExShrinkSidebar.Script.Utils;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using Application = System.Windows.Application;
using Color = System.Windows.Media.Color;

namespace ExShrinkSidebar.Script.Core;

/// <summary>在界面线程替换整套应用颜色，不参与按钮配置的保存。</summary>
internal static class ThemeManager
{
    // 首次启动和异常恢复使用深色。
    public const string Dark = "dark";
    // 浅色标识不随语言变化。
    public const string Light = "light";
    public static string Current { get; private set; } = Dark;
    private static readonly ResourceDictionary Overlay = new();
    private static string PreferencePath => Path.Combine(
        Path.GetDirectoryName(ResHelper.GetButtonConfigPath())!, "appearance.json");

    /// <summary>创建首窗前读取偏好，无偏好时静默采用深色，异常时保留深色基线。</summary>
    public static void Initialize()
    {
        Application.Current.Dispatcher.VerifyAccess();
        if (!Application.Current.Resources.MergedDictionaries.Contains(Overlay))
        {
            Application.Current.Resources.MergedDictionaries.Add(Overlay);
            Overlay.MergedDictionaries.Add(new ResourceDictionary());
        }
        try
        {
            string id = Dark;
            try
            {
                using var stream = File.OpenRead(PreferencePath);
                using var preference = JsonDocument.Parse(stream);
                id = preference.RootElement.GetProperty("id").GetString() ?? throw new InvalidDataException();
            }
            catch (FileNotFoundException) { /* 初次使用尚无偏好。 */ }
            catch (DirectoryNotFoundException) { /* 初次使用尚无配置目录。 */ }

            Overlay.MergedDictionaries[0] = LoadPalette(id);
            Current = id;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceError(ex.ToString());
            Overlay.MergedDictionaries[0] = new ResourceDictionary();
            Current = Dark;
#if DEBUG
            if (UiAcceptance.Automatic) { UiAcceptance.ThemeWarnings++; return; }
#endif
            System.Windows.MessageBox.Show(UiTextCatalog.Get("Ui_ThemeFallback"), "ExShrinkSidebar",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>用同目录原子替换提交偏好，提交失败时恢复原配色并允许重试。</summary>
    public static void Switch(string id)
    {
        Application.Current.Dispatcher.VerifyAccess();
        var previous = Overlay.MergedDictionaries[0];
        string? pending = null;
        try
        {
            var candidate = LoadPalette(id);
            string path = PreferencePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            pending = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(pending, JsonSerializer.Serialize(new { id }));
            Overlay.MergedDictionaries[0] = candidate;
            File.Move(pending, path, true);
            Current = id;
        }
        catch (Exception ex)
        {
            if (Overlay.MergedDictionaries[0] != previous)
                Overlay.MergedDictionaries[0] = previous;
            System.Diagnostics.Trace.TraceError(ex.ToString());
            if (pending != null)
            {
                try { File.Delete(pending); }
                catch (Exception cleanup) { System.Diagnostics.Trace.TraceWarning(cleanup.ToString()); }
            }
#if DEBUG
            if (UiAcceptance.Automatic) { UiAcceptance.ThemeWarnings++; return; }
#endif
            System.Windows.MessageBox.Show(UiTextCatalog.Get("Ui_ThemeFailed"), "ExShrinkSidebar",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>启动与切换共用基线白名单，检查版本和完整性，按原类型创建颜色或冻结画刷。</summary>
    private static ResourceDictionary LoadPalette(string id)
    {
        string name = id switch
        {
            Dark => "FluentDark",
            Light => "FluentLight",
            _ => throw new InvalidDataException()
        };
        using var stream = Application.GetResourceStream(new Uri($"Asset/Themes/{name}.json", UriKind.Relative)).Stream;
        var config = JsonSerializer.Deserialize<ThemeConfig>(stream);
        var baseline = new ResourceDictionary { Source = new Uri("/ExShrinkSidebar;component/UI/Styles/Colors.xaml", UriKind.Relative) };
        if (config?.Version != 1 || config.Id != id || config.Colors?.Count != baseline.Count)
            throw new InvalidDataException();

        var palette = new ResourceDictionary();
        foreach (string key in baseline.Keys)
        {
            if (!config.Colors.TryGetValue(key, out var value) || value is not { Length: 7 or 9 } || value[0] != '#')
                throw new InvalidDataException(key);
            var color = (Color)System.Windows.Media.ColorConverter.ConvertFromString(value);
            if (baseline[key] is Color)
                palette.Add(key, color);
            else if (baseline[key] is SolidColorBrush)
            {
                var brush = new SolidColorBrush(color);
                brush.Freeze();
                palette.Add(key, brush);
            }
            else throw new InvalidDataException(key);
        }
        return palette;
    }
}
