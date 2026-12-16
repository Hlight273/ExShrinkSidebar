using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ExShrinkSidebar.Script.Core.Event;
using ExShrinkSidebar.Script.Localization;
using ExShrinkSidebar.UI.Views.EditConfigView;

namespace ExShrinkSidebar.UI.Views.MainWindow
{
    public partial class AddConfigButton : System.Windows.Controls.UserControl
    {

        public AddConfigButton()
        {
            InitializeComponent();
            IconText.Text = UiTextCatalog.Get(UiTextCatalog.ScriptEditorEntry);
            EVENT.on<LanguageChangedEventArg>(EventIds.ON_LANGUAGE_CHANGED, OnLanguageChanged);
            Unloaded += OnUnloaded;
        }

        private void OnClick(object sender, MouseButtonEventArgs e)
        {
            ((App)System.Windows.Application.Current).OpenEditor();
        }

        private void OnHover(object sender, System.Windows.Input.MouseEventArgs e)
        {
            RootBorder.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(60, 255, 255, 255));
        }

        private void OnLeave(object sender, System.Windows.Input.MouseEventArgs e)
        {
            RootBorder.Background = System.Windows.Media.Brushes.Transparent;
        }

        private void OnLanguageChanged(object sender, LanguageChangedEventArg e)
        {
            IconText.Text = UiTextCatalog.Get(UiTextCatalog.ScriptEditorEntry);
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            EVENT.off<LanguageChangedEventArg>(EventIds.ON_LANGUAGE_CHANGED, OnLanguageChanged);
            Unloaded -= OnUnloaded;
        }
    }
}
