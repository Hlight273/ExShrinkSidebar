using System.Windows;
using static ExShrinkSidebar.Script.Localization.UiTextCatalog;

namespace ExShrinkSidebar.UI.Views.EditConfigView;

/// <summary>收集编辑器关闭选择，由编辑会话执行保存并处理失败。</summary>
public partial class EditorClosePrompt : Window
{
    /// <summary>对话框确认后，指示是否先提交工作副本。</summary>
    internal bool SaveRequested { get; private set; }

    /// <summary>按当前语言显示关闭提示及三个操作。</summary>
    internal EditorClosePrompt()
    {
        InitializeComponent();
        Title = Get(ConfigEditorTitle);
        Question.Text = Get(ProfilePrompt);
        Save.Content = Get(ProfileSave);
        Discard.Content = Get(ProfileDiscard);
        Cancel.Content = Get(ProfileCancel);
    }

    /// <summary>记录保存或放弃的明确选择，关闭和 Esc 由窗口作为取消处理。</summary>
    private void Choose(object sender, RoutedEventArgs e)
    {
        SaveRequested = sender == Save;
        DialogResult = true;
    }
}
