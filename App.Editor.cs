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
            if (Editor.WindowState == WindowState.Minimized) Editor.WindowState = WindowState.Normal;
            Editor.Activate();
            return;
        }
        Editor = new AddConfigPanel();
        Editor.Closed += (_, _) => Editor = null;
        Editor.Init();
        Editor.Show();
    }
}
