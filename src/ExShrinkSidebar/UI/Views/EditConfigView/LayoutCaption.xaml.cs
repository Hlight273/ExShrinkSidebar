using System.Windows;

namespace ExShrinkSidebar.UI.Views.EditConfigView;

/// <summary>桌面布局各级窗口共用的自绘标题栏，不持有草稿或提交配置。</summary>
public partial class LayoutCaption : System.Windows.Controls.UserControl
{
    /// <summary>加载标题、布局图标和窗口控制按钮。</summary>
    public LayoutCaption()
    {
        InitializeComponent();
        ActionIcon.Source = new System.Windows.Media.Imaging.BitmapImage(
            new System.Uri(ExShrinkSidebar.Resources.ResHelper.GetExConfigTypeIconPath(Models.ExConfigType.DesktopLayout)));
    }

    /// <summary>最小化当前窗口，保留本层编辑状态。</summary>
    private void Minimize(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(Window.GetWindow(this));

    /// <summary>按当前窗口状态切换最大化和还原。</summary>
    private void ToggleSize(object sender, RoutedEventArgs e)
    {
        var window = Window.GetWindow(this);
        if (window.WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(window);
        else SystemCommands.MaximizeWindow(window);
    }

    /// <summary>沿用窗口关闭路径，不触发确认操作。</summary>
    private void Cancel(object sender, RoutedEventArgs e) => Window.GetWindow(this).Close();
}
