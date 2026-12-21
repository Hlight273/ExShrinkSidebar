using ExShrinkSidebar.Core.Dock;
using ExShrinkSidebar.Resources;
using ExShrinkSidebar.Services;
using ExShrinkSidebar.Core.Events;
using ExShrinkSidebar.Localization;
using ExShrinkSidebar.UI.Views.ContextMenu;
using ExShrinkSidebar.UI.Views.MainWindow;
using System;
using System.Drawing;
using System.Globalization;
using System.Windows;
using Application = System.Windows.Application;
using Forms = System.Windows.Forms;

namespace ExShrinkSidebar
{
    public partial class App : Application
    {
        private Forms.NotifyIcon? _notifyIcon;
        private ContextMenuManager? _trayMenuManager;

        /// <summary>在 WPF 初始化和创建任何窗口之前统一设置进程的逐显示器 DPI 模式。</summary>
        [System.Runtime.CompilerServices.ModuleInitializer]
        internal static void InitializeDpi()
        {
            Forms.Application.SetHighDpiMode(Forms.HighDpiMode.PerMonitorV2);
        }

        /// <summary>统一托盘与编辑器的语言入口，验收模式下允许没有托盘。</summary>
        internal void ChangeLanguage(string cultureName)
        {
            LocalizationHelper.ApplyCulture(cultureName);
            _trayMenuManager?.RebuildMenu();
            EVENT.emit(EventIds.ON_LANGUAGE_CHANGED, this, new LanguageChangedEventArg { CultureName = cultureName });
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.Default;

            LocalizationHelper.ApplyCulture(CultureInfo.CurrentUICulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
                ? "zh-CN"
                : "en-US");

#if DEBUG
            if (e.Args.Contains("--ui-test", StringComparer.OrdinalIgnoreCase))
            {
                UiAcceptance.Start(this, e.Args);
                return;
            }
#endif
            ThemeManager.Initialize();
            Platform.HiddenWindows.Restore();
            DockState.SetEdge(DockEdge.Top);
            var mainWindow = CreateMainWindow();

            SetupNotifyIcon();

            mainWindow.Show();
        }

        /// <summary>跨屏提交后仅重建一次 Dock，按原显隐状态展开或隐藏。</summary>
        public void RecreateMainWindow(bool showDock = false)
        {
            MainWindow?.Close();
            var window = CreateMainWindow();
            window.InitiallyShown = showDock;
            window.Show();
        }

        private MainWindow CreateMainWindow()
        {
            var mainWindow = new MainWindow();
            MainWindow = mainWindow;
            return mainWindow;
        }
        protected override void OnExit(ExitEventArgs e)
        {
            DesktopLayoutManager.Stop();
            if (_notifyIcon != null)
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
            }
            base.OnExit(e);
        }

        //初始化托盘图标
        private void SetupNotifyIcon()
        {
            _notifyIcon = new Forms.NotifyIcon
            {
                Visible = true,
                Text = "ExShrinkSidebar",
                Icon = new Icon(ResHelper.GetPath("exicon256.ico"))
            };

            _trayMenuManager = new ContextMenuManager(_notifyIcon);
        }
    }
}
