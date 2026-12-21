using ExShrinkSidebar.Core.Dock;
using ExShrinkSidebar.Services;
using ExShrinkSidebar.Models;
using ExShrinkSidebar.Core.Events;
using ExShrinkSidebar.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ExShrinkSidebar.UI.Views.ContextMenu
{
    public class ContextMenuManager
    {
        private readonly NotifyIcon _notifyIcon;
        private readonly ContextMenuStrip _menu;

        public ContextMenuManager(NotifyIcon notifyIcon)
        {
            _notifyIcon = notifyIcon;
            _menu = new ContextMenuStrip();
            BuildMenu();
        }

        private void BuildMenu()
        {
            //清空旧菜单
            _menu.Items.Clear();

            var app = (App)System.Windows.Application.Current;
            _menu.Items.Add(UiTextCatalog.Get(UiTextCatalog.ConfigEditorTitle), null, (_, _) => app.OpenEditor());
            var profiles = new ToolStripMenuItem(UiTextCatalog.Get(UiTextCatalog.ProfileSwitch));
            profiles.DropDownItems.Add(string.Empty);
            profiles.DropDownOpening += (_, _) =>
            {
                // 点击时再次检查编辑器，避免菜单展开后出现过期选择。
                profiles.DropDownItems.Clear();
                var manager = ConfigManager.Instance;
                foreach (var profile in manager.Config.profiles)
                {
                    var id = profile.id;
                    var item = new ToolStripMenuItem(profile.name.Replace("&", "&&"))
                    {
                        Checked = id == manager.Config.activeProfileId,
                        Enabled = app.Editor == null
                    };
                    item.Click += (_, _) => app.Dispatcher.Invoke(() =>
                    {
                        if (app.Editor != null || id == manager.Config.activeProfileId ||
                            !manager.Config.profiles.Any(p => p.id == id)) return;
                        var draft = manager.CloneConfig(manager.Config);
                        draft.activeProfileId = id;
                        manager.UpdateAndSave(draft);
                    });
                    profiles.DropDownItems.Add(item);
                }
            };
            _menu.Items.Add(profiles);
            var running=new ToolStripMenuItem(UiTextCatalog.Get("WsRunning"));
            running.DropDownItems.Add(string.Empty);
            running.DropDownOpening+=(_,_)=>{
                running.DropDownItems.Clear();
                foreach(var (key,session) in DesktopLayoutManager.Sessions)
                {
                    var profile=ConfigManager.Instance.Config.profiles.FirstOrDefault(p=>p.id==key.Profile);
                    if(profile==null)continue;
                    var label=$"{profile.name} / {session.Root.name} · {session.Status}";
                    var entry=new ToolStripMenuItem(label.Replace("&","&&"));
                    foreach(var action in new[]{"WsShow","WsMin","WsHide","WsApply","WsRetry"})
                    {
                        var command=entry.DropDownItems.Add(UiTextCatalog.Get(action),null,(_,_)=>{
                            if(!DesktopLayoutManager.Sessions.TryGetValue(key,out var current) || current!=session)return;
                            if(action is "WsMin" or "WsHide")
                                DesktopLayoutManager.Activate(session.Root, false, profile:key.Profile, collapse: action=="WsMin"?CollapsePolicy.Minimize:CollapsePolicy.Hide);
                            else
                                DesktopLayoutManager.Activate(session.Root,false,action=="WsRetry",action=="WsApply",key.Profile);
                        });
                        command.Enabled=action switch
                        {
                            "WsApply"=>session.Wanted && !session.Busy,
                            "WsRetry"=>session.Errors.Count>0 && !session.Busy,
                            "WsShow"=>true,
                            _=>session.Slots.Values.Any(s=>s.Window.Verified)
                        };
                    }
                    running.DropDownItems.Add(entry);
                }
                running.DropDownItems.Add(UiTextCatalog.Get("WsRestore"),null,(_,_)=>Platform.HiddenWindows.Restore());
            };
            _menu.Items.Add(running);
            _menu.Items.Add(new ToolStripSeparator());

            //切换语言功能
            var languageMenu = new ToolStripMenuItem(UiTextCatalog.Get(UiTextCatalog.TrayLanguageMenu));
            var zhItem = CreateLanguageMenuItem("zh-CN", UiTextCatalog.Get(UiTextCatalog.LanguageZhCn));
            var enItem = CreateLanguageMenuItem("en-US", UiTextCatalog.Get(UiTextCatalog.LanguageEnUs));
            languageMenu.DropDownItems.Add(zhItem);
            languageMenu.DropDownItems.Add(enItem);
            _menu.Items.Add(languageMenu);

            //line
            _menu.Items.Add(new ToolStripSeparator());

            //切换显示屏功能
            var screenMenu = new ToolStripMenuItem("更新所处显示屏");
            screenMenu.DropDownOpening += OnScreenMenuOpening; //在鼠标移入时动态生成列表
            _menu.Items.Add(screenMenu);

            //line
            _menu.Items.Add(new ToolStripSeparator());

            //退出功能
            var exitItem = new ToolStripMenuItem(UiTextCatalog.Get(UiTextCatalog.TrayExit));
            exitItem.Click += (_, _) => app.RequestExit();
            _menu.Items.Add(exitItem);

            //设置新菜单
            _notifyIcon.ContextMenuStrip = _menu;
        }

        //动态生成显示器列表
        private void OnScreenMenuOpening(object? sender, EventArgs e)
        {
            var parentItem = sender as ToolStripMenuItem;
            if (parentItem == null) return;

            parentItem.DropDownItems.Clear();

            var screens = Screen.AllScreens;
            for (int i = 0; i < screens.Length; i++)
            {
                var screen = screens[i];
                int index = i;
                var item = new ToolStripMenuItem(GetScreenMenuText(screen, index))
                {
                    Checked = index == DockState.CurrentScreenIndex
                };
                item.Click += (s, args) => OnChangeScreenClicked(index);
                parentItem.DropDownItems.Add(item);
            }

            //兜底
            if (screens.Length == 0)
            {
                var emptyItem = new ToolStripMenuItem("无可用显示器");
                emptyItem.Enabled = false;
                parentItem.DropDownItems.Add(emptyItem);
            }
        }

        //点击显示器菜单项
        private void OnChangeScreenClicked(int screenIndex)
        {
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
            {
                return;
            }

            if (dispatcher.CheckAccess())
            {
                DockState.SetScreenIndex(screenIndex);
                return;
            }

            dispatcher.BeginInvoke(new Action(() => DockState.SetScreenIndex(screenIndex)));
        }

        private static string GetScreenMenuText(Screen screen, int index)
        {
            var primaryLabel = screen.Primary ? "（主显示器）" : string.Empty;
            return $"显示器 {index + 1}：{screen.DeviceName}{primaryLabel}";
        }

        private ToolStripMenuItem CreateLanguageMenuItem(string cultureName, string text)
        {
            var currentCulture = Asset.Properties.StringResources.Culture?.Name
                                 ?? System.Globalization.CultureInfo.CurrentUICulture.Name;

            var menuItem = new ToolStripMenuItem(text)
            {
                Checked = string.Equals(currentCulture, cultureName, StringComparison.OrdinalIgnoreCase)
            };
            menuItem.Click += (_, __) => ((App)System.Windows.Application.Current).ChangeLanguage(cultureName);
            return menuItem;
        }

        //供外部调用
        public void RebuildMenu()
        {
            BuildMenu();
        }
    }
}
