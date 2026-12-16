using System.Windows.Controls;
using ExShrinkSidebar.Script.Localization;
using ExShrinkSidebar.Script.Model;

namespace ExShrinkSidebar.UI.Views.EditConfigView;

/// <summary>持有一个根节点，整张卡片作为同级拖拽的占位与命中区域。</summary>
public partial class RootConfigCard : Border
{
    /// <summary>绑定工作副本节点和同级序号，将根手柄交给节点已有的捕获逻辑。</summary>
    internal RootConfigCard(ButtonConfig config, int ordinal)
    {
        InitializeComponent();
        Node.SetData(config, 0, null, ordinal);
        Tag = Node;
        Header.Text = UiTextCatalog.Get(UiTextCatalog.RootCardTitle);
        Handle.ToolTip = UiTextCatalog.Get(UiTextCatalog.DragToReorder);
        Handle.PreviewMouseLeftButtonDown += Node.DragHandle_MouseDown;
        Handle.PreviewMouseMove += Node.DragHandle_MouseMove;
        Handle.PreviewMouseLeftButtonUp += Node.DragHandle_EndCapture;
        Handle.LostMouseCapture += Node.DragHandle_EndCapture;
    }
}
