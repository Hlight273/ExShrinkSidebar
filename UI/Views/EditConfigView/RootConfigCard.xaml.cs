using System.Windows.Controls;
using ExShrinkSidebar.Script.Localization;
using ExShrinkSidebar.Script.Model;

namespace ExShrinkSidebar.UI.Views.EditConfigView;

/// <summary>持有一个根节点，整张卡片作为同级拖拽的占位与命中区域。</summary>
public partial class RootConfigCard : Border
{
    /// <summary>绑定工作副本节点和同级序号，根节点与子节点共用行内握把。</summary>
    internal RootConfigCard(ButtonConfig config, int ordinal)
    {
        InitializeComponent();
        Node.SetData(config, 0, null, ordinal);
        Tag = Node;
        System.Windows.Automation.AutomationProperties.SetName(this, UiTextCatalog.Get(UiTextCatalog.RootCardTitle));
    }
}
