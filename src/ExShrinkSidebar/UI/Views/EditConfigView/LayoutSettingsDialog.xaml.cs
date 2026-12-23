using System.Windows;
using ExShrinkSidebar.Models;
using static ExShrinkSidebar.Localization.UiTextCatalog;

namespace ExShrinkSidebar.UI.Views.EditConfigView;

/// <summary>布局设置只在确认后替换编辑器副本。</summary>
public partial class LayoutSettingsDialog : Window
{
    private readonly DesktopLayoutConfig draft;
    /// <summary>布局名称随设置一起提交，取消时保留父草稿。</summary>
    public string DraftName { get; set; }

    /// <summary>保留当前位置与重新排布互斥，只在选中时写入布尔策略。</summary>
    public bool KeepPosition
    {
        get => !draft.Reapply;
        set { if (value) draft.Reapply = false; }
    }

    /// <summary>建立私有策略副本，只在确认后向布局会话提交。</summary>
    internal LayoutSettingsDialog(LayoutDraft root)
    {
        DraftName = root.Name;
        draft = root.Settings with {};
        InitializeComponent();
        Behavior.ItemsSource = new Dictionary<bool,string>{{false,Get("WsMin")},{true,Get("WsHide")}};
        Policy.ItemsSource = new Dictionary<CollapsePolicy,string>
        {
            {CollapsePolicy.Minimize,Get("WsMin")},{CollapsePolicy.Hide,Get("WsHide")},{CollapsePolicy.Follow,Get("WsFollow")}
        };
        DataContext = draft;
        Closed += (_,_)=>{
            if(DialogResult!=true)return;
            root.Settings=draft;
            root.Name=DraftName.Trim();
        };
    }

    /// <summary>仅在启用互斥时要求组键，避免隐式落入其他组。</summary>
    private void Confirm(object sender,RoutedEventArgs e)
    {
        if(draft.Exclusive && string.IsNullOrWhiteSpace(draft.Group))
        {
            System.Windows.MessageBox.Show(this,Get("WsInvalidGroup"));
            return;
        }
        DialogResult=true;
    }
}
