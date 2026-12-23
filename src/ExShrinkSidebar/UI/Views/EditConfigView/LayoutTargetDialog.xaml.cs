using ExShrinkSidebar.Models;
using System.IO;
using System.Windows;
using static ExShrinkSidebar.Localization.UiTextCatalog;

namespace ExShrinkSidebar.UI.Views.EditConfigView;

/// <summary>窗口参数只编辑独立记录，防止修改正在用作历史键的对象。</summary>
public partial class LayoutTargetDialog : Window
{
    internal DesktopWindowConfig Result { get; }
    /// <summary>仅本次编辑使用的共享开关，临时取消勾选不丢失输入。</summary>
    public bool Sharing { get; set; }

    /// <summary>保留已捕获的目标与识别规则，目录不暴露程序参数。</summary>
    internal LayoutTargetDialog(DesktopWindowConfig source)
    {
        Sharing = !string.IsNullOrWhiteSpace(source.Rules.Share);
        InitializeComponent();
        Result = source with { Rules = source.Rules with {} };
        PathLabel.Text = Get(source.Folder ? "WsFolder" : "WsPath");
        if (source.Folder) Launch.Visibility = Visibility.Collapsed;
        Reuse.ItemsSource = new Dictionary<ReuseMode,string>
        {
            [ReuseMode.PreferExisting] = Get("WsPrefer"),
            [ReuseMode.New] = Get("WsNew"),
            [ReuseMode.ExistingOnly] = Get("WsOnly")
        };
        DataContext = Result;
    }

    /// <summary>选择目标后补齐空名称，不覆盖用户已命名的窗口。</summary>
    private void Browse(object sender, RoutedEventArgs e)
    {
        string path;
        if (Result.Folder)
        {
            var picker = new Microsoft.Win32.OpenFolderDialog();
            if (picker.ShowDialog(this) != true) return;
            path = picker.FolderName;
        }
        else
        {
            var picker = new Microsoft.Win32.OpenFileDialog { Filter = "EXE|*.exe" };
            if (picker.ShowDialog(this) != true) return;
            path = picker.FileName;
        }
        Result.Path = path;
        if (string.IsNullOrWhiteSpace(Result.Name)) Result.Name = Path.GetFileNameWithoutExtension(path);
        DataContext = null;
        DataContext = Result;
    }

    /// <summary>拒绝含糊的相对路径，允许保存暂时脱机的设备路径。</summary>
    private void Confirm(object sender, RoutedEventArgs e)
    {
        Result.Path = Result.Path.Trim();
        if (string.IsNullOrWhiteSpace(Result.Name) || !Path.IsPathFullyQualified(Result.Path) ||
            !Result.Folder && !Result.Path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            Error.Text = Get("WsTarget");
            return;
        }
        if (Sharing && string.IsNullOrWhiteSpace(Result.Rules.Share))
        {
            Error.Text = Get("WsShareError");
            return;
        }
        Result.Rules.Share = Sharing ? Result.Rules.Share.Trim() : "";
        DialogResult = true;
    }
}
