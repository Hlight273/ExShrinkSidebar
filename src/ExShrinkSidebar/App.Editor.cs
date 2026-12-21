using ExShrinkSidebar.UI.Views.EditConfigView;
using System.Windows;

namespace ExShrinkSidebar;

public partial class App
{
    /// <summary>应用级会话不依赖可重建的侧边栏窗口。</summary>
    internal AddConfigPanel? Editor { get; private set; }

    /// <summary>从侧边栏或托盘打开同一份工作副本。</summary>
    internal void OpenEditor()
    {
        if (Editor != null)
        {
            if (Editor.PendingClosePrompt is { } prompt)
            {
                if (prompt.IsVisible) prompt.Activate();
                return;
            }
            if (Editor.WindowState == WindowState.Minimized) Editor.WindowState = WindowState.Normal;
            Editor.Activate();
            return;
        }
        if (!Services.ConfigManager.Instance.RefreshFromDisk()) return;
        Editor = new AddConfigPanel();
        Editor.Closed += (_, _) => Editor = null;
        Editor.Init();
        Editor.Show();
    }

    /// <summary>托盘退出须等待编辑器完成关闭，重复请求只唤回现有确认窗。</summary>
    internal void RequestExit()
    {
        if (Editor?.PendingClosePrompt != null)
        {
            OpenEditor();
            return;
        }
        Editor?.Close();
        if (Editor == null)
        {
            Services.DesktopLayoutManager.Stop();
            Shutdown();
        }
    }
}
