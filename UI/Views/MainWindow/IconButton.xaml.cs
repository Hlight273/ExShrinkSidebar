using ExShrinkSidebar.Script.Core;
using ExShrinkSidebar.Script.Extensions;
using ExShrinkSidebar.Script.Model;
using ExShrinkSidebar.Script.Utils;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Media.Imaging;

namespace ExShrinkSidebar.UI.Views.MainWindow
{
    public partial class IconButton : System.Windows.Controls.UserControl
    {
        private ButtonConfig? _cfg;

        public IconButton()
        {
            InitializeComponent();
        }

        public void SetData(ButtonConfig cfg)
        {
            _cfg = cfg;
            IconText.Text = cfg.name.TruncateWithEllipsis(8);
            IconText.ToolTip = cfg.name;
            IconImage.Source = new BitmapImage(new Uri( ResHelper.GetExConfigTypeIconPath(cfg)));
        }

        private void OnClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (_cfg != null) BtnCfgLogicRunner.Run(_cfg);
        }

    }
}
