using ExShrinkSidebar.Resources;
using ExShrinkSidebar.Services;
using ExShrinkSidebar.Extensions;
using ExShrinkSidebar.Models;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static ExShrinkSidebar.Localization.UiTextCatalog;

namespace ExShrinkSidebar.UI.Views.MainWindow
{
    public partial class IconButton : System.Windows.Controls.UserControl
    {
        private ButtonConfig? _cfg;
        private readonly DispatcherTimer _status = new(){Interval=TimeSpan.FromSeconds(1)};

        public IconButton()
        {
            InitializeComponent();
            _status.Tick+=RefreshStatus;
            Loaded+=(_,_)=>{if(_cfg?.configType==ExConfigType.DesktopLayout)_status.Start();};
            Unloaded+=(_,_)=>_status.Stop();
        }

        public void SetData(ButtonConfig cfg)
        {
            _cfg = cfg;
            IconText.Text = cfg.name.TruncateWithEllipsis(8);
            IconText.ToolTip = cfg.name;
            IconImage.Source = cfg.configType == ExConfigType.DesktopLayout && string.IsNullOrEmpty(cfg.icon)
                ? (System.Windows.Media.ImageSource)FindResource("Layout.ActionIcon")
                : new BitmapImage(new Uri(ResHelper.GetExConfigTypeIconPath(cfg)));
            if(cfg.configType!=ExConfigType.DesktopLayout)return;
            var menu=new System.Windows.Controls.ContextMenu {Style=(Style)FindResource("Dock.Menu"), ItemContainerStyle=(Style)FindResource("Dock.MenuItem")};
            ContextMenu=menu;
            RefreshStatus(null,EventArgs.Empty);
            menu.Opened+=(_,_)=>{
                menu.Items.Clear();
                var key=(ConfigManager.Instance.Config.activeProfileId,cfg.id);
                DesktopLayoutManager.Sessions.TryGetValue(key,out var session);
                bool running=session?.Slots.Values.Any(s=>s.Window.Verified)==true;
                foreach(string name in new[]{"WsShow","WsMin","WsHide","WsApply","WsUpdate","WsRetry","WsEdit"})
                {
                    var item=new System.Windows.Controls.MenuItem{Header=Get(name),IsEnabled=name switch
                    {
                        "WsEdit" or "WsShow"=>true,
                        "WsApply"=>running && session!.Wanted && !session.Busy,
                        "WsRetry"=>session?.Errors.Count>0 && !session.Busy,
                        _=>running
                    }};
                    item.Click+=(_,_)=>{
                        if(!IsLoaded || ConfigManager.Instance.Config.activeProfileId!=key.activeProfileId)return;
                        switch(name)
                        {
                            case "WsEdit":case "WsUpdate":
                                var app=(App)System.Windows.Application.Current;
                                app.OpenEditor();
                                if(app.Editor?.IsEnabled==true)app.Editor.EditDesktopLayout(cfg,name=="WsUpdate"?session:null);
                                else System.Windows.MessageBox.Show(Get("WsChanged"));
                                break;
                            case "WsMin":case "WsHide":
                                DesktopLayoutManager.Activate(cfg, false, collapse: name=="WsMin"?CollapsePolicy.Minimize:CollapsePolicy.Hide);
                                break;
                            default:DesktopLayoutManager.Activate(cfg,false,name=="WsRetry",name=="WsApply");break;
                        }
                        RefreshStatus(null,EventArgs.Empty);
                    };
                    menu.Items.Add(item);
                }
            };
        }

        /// <summary>仅在桌面布局按钮可见期间采样状态，无需在系统范围安装事件钩子。</summary>
        private void RefreshStatus(object? sender,EventArgs e)
        {
            if(_cfg==null)return;
            DesktopLayoutManager.Sessions.TryGetValue((ConfigManager.Instance.Config.activeProfileId,_cfg.id),out var session);
            var status=session?.Status??Get("WsOff");
            ToolTip=IconText.ToolTip=_cfg.name+Environment.NewLine+status;
            StatusDot.Visibility=session==null||status.StartsWith(Get("WsOff"))?Visibility.Collapsed:Visibility.Visible;
            StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,
                status.StartsWith(Get("WsError"))?"Brush.Node.Warning":status.StartsWith(Get("WsVisible"))?"Brush.Profile.Success":"Brush.Node.Icon");
        }

        private void OnClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (_cfg != null) BtnCfgLogicRunner.Run(_cfg);
        }

    }
}
