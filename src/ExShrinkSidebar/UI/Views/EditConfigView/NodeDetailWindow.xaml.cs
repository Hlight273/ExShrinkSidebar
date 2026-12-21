using ExShrinkSidebar.Resources;
using ExShrinkSidebar.Localization;
using ExShrinkSidebar.Models;
using Microsoft.Win32;
using System.Windows;

namespace ExShrinkSidebar.UI.Views.EditConfigView
{
    public partial class NodeDetailWindow : Window
    {
        // 详情输入在确认时一次写回节点，尺寸保留原始文本以兼容既有的数值处理。
        private sealed class ParameterDraft
        {
            public string Path { get; set; } = string.Empty;
            public string Arguments { get; set; } = string.Empty;
            public string Width { get; set; } = string.Empty;
            public string Height { get; set; } = string.Empty;
            public ExWindowCorner? Corner { get; set; }
            public bool PlacementEnabled { get; set; }
        }

        private ButtonConfig _cfg = null!;
        private ParameterDraft _draft = new();

        public NodeDetailWindow()
        {
            InitializeComponent();
            CornerBox.ItemsSource = System.Enum.GetValues<ExWindowCorner>()
                .ToDictionary(corner => corner, corner => UiTextCatalog.Get("Ui_Corner" + corner));
            ArgumentsLabel.Text = UiTextCatalog.Get(UiTextCatalog.DetailArguments);
            CornerLabel.Text = UiTextCatalog.Get(UiTextCatalog.DetailCorner);
            WidthLabel.Text = UiTextCatalog.Get(UiTextCatalog.DetailWidth);
            HeightLabel.Text = UiTextCatalog.Get(UiTextCatalog.DetailHeight);
            BrowseBtn.Content = UiTextCatalog.Get(UiTextCatalog.DetailBrowse);
            CancelBtn.Content = UiTextCatalog.Get(UiTextCatalog.DetailCancel);
            ConfirmBtn.Content = UiTextCatalog.Get(UiTextCatalog.DetailConfirm);
        }

        /// <summary>从节点参数建立独立草稿并加载当前动作对应的字段。</summary>
        public void Init(ButtonConfig cfg)
        {
            _cfg = cfg;
            var arg = cfg.arg ?? new ButtonConfigNodeArg();
            _draft = new ParameterDraft
            {
                Path = arg.path ?? string.Empty,
                Arguments = arg.arguments ?? string.Empty,
                Corner = arg.windowCorner,
                Width = arg.windowWidth > 0 ? arg.windowWidth.ToString() : string.Empty,
                Height = arg.windowHeight > 0 ? arg.windowHeight.ToString() : string.Empty,
                PlacementEnabled = cfg.configType == ExConfigType.OpenFolder && arg.windowCorner.HasValue
            };
            DataContext = _draft;
            Title = TitleText.Text = $"{cfg.name} {UiTextCatalog.Get(UiTextCatalog.DetailWindowSuffix)}";
            TypeIcon.Source = new System.Windows.Media.Imaging.BitmapImage(
                new Uri(ResHelper.GetExConfigTypeIconPath(cfg.configType)));
            EnablePlacementCheckBox.Content = UiTextCatalog.Get(UiTextCatalog.DetailEnablePlacement);

            SetupLayout();
        }

        private void SetupLayout()
        {
            PathRow.Visibility = Visibility.Collapsed;
            ArgumentsRow.Visibility = Visibility.Collapsed;
            EnablePlacementCheckBox.Visibility = Visibility.Collapsed;
            PlacementRow.Visibility = Visibility.Collapsed;

            switch (_cfg.configType)
            {
                case ExConfigType.OpenFolder:
                    PathLabel.Text = UiTextCatalog.Get(UiTextCatalog.DetailFolderPath);
                    PathRow.Visibility = Visibility.Visible;
                    EnablePlacementCheckBox.Visibility = Visibility.Visible;
                    PlacementRow.Visibility = EnablePlacementCheckBox.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
                    HintText.Text = UiTextCatalog.Get(UiTextCatalog.DetailHintOpenFolder);
                    break;
                case ExConfigType.Execute:
                    PathLabel.Text = UiTextCatalog.Get(UiTextCatalog.DetailExecuteTarget);
                    PathRow.Visibility = Visibility.Visible;
                    ArgumentsRow.Visibility = Visibility.Visible;
                    HintText.Text = UiTextCatalog.Get(UiTextCatalog.DetailHintExecute);
                    break;
                default:
                    HintText.Text = UiTextCatalog.Get(UiTextCatalog.DetailHintNone);
                    break;
            }
        }

        private void BrowseBtn_Click(object sender, RoutedEventArgs e)
        {
            if (_cfg.configType == ExConfigType.OpenFolder)
            {
                using var dialog = new System.Windows.Forms.FolderBrowserDialog();
                dialog.InitialDirectory = _draft.Path;
                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    PathBox.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, dialog.SelectedPath);
                }

                return;
            }

            var fileDialog = new Microsoft.Win32.OpenFileDialog
            {
                CheckFileExists = true,
                Filter = UiTextCatalog.Get(UiTextCatalog.FileDialogAllFiles)
            };

            if (fileDialog.ShowDialog() == true)
            {
                PathBox.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, fileDialog.FileName);
            }
        }

        private void EnablePlacementCheckBox_Changed(object sender, RoutedEventArgs e)
        {
            PlacementRow.Visibility = EnablePlacementCheckBox.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ConfirmBtn_Click(object sender, RoutedEventArgs e)
        {
            _cfg.arg ??= new ButtonConfigNodeArg();
            _cfg.arg.path = _draft.Path.Trim();
            _cfg.arg.arguments = _draft.Arguments.Trim();

            if (_draft.PlacementEnabled && _draft.Corner is ExWindowCorner corner)
            {
                _cfg.arg.windowCorner = corner;
                _cfg.arg.windowWidth = ParseIntOrZero(_draft.Width);
                _cfg.arg.windowHeight = ParseIntOrZero(_draft.Height);
            }
            else
            {
                _cfg.arg.windowCorner = null;
                _cfg.arg.windowWidth = 0;
                _cfg.arg.windowHeight = 0;
            }

            DialogResult = true;
            Close();
        }

        private int ParseIntOrZero(string value)
        {
            return int.TryParse(value, out var result) && result > 0 ? result : 0;
        }

        private void CancelBtn_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        /// <summary>仅从自绘标题区域拖动窗口，关闭按钮独立处理取消操作。</summary>
        private void OnDragMove(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (e.LeftButton == System.Windows.Input.MouseButtonState.Pressed)
                DragMove();
        }
    }
}
