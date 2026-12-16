using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ExShrinkSidebar.Script.Core;
using ExShrinkSidebar.Script.Model;
using static ExShrinkSidebar.Script.Localization.UiTextCatalog;
using TextBox = System.Windows.Controls.TextBox;

namespace ExShrinkSidebar.UI.Views.EditConfigView;

/// <summary>管理编辑会话中的方案，只有主编辑器负责将草稿提交到磁盘。</summary>
public partial class ProfileManagerWindow : Window
{
    // 行只负责显示和临时输入，未确认的新增行不进入方案集合。
    private sealed record Row(ConfigProfile Profile, string Name, string Badge, bool Editing, bool CanEdit, bool CanDelete)
    {
        /// <summary>逐次接收输入；仅在确认通过后写入工作副本，取消时随行丢弃。</summary>
        public string DraftName { get; set; } = Name;
    }

    private readonly List<ConfigProfile> _profiles;
    private ConfigProfile? _pending;
    private ConfigProfile? _copyFrom;
    private Row? _editingRow;
    private System.Windows.Point? _grab;

    /// <summary>返回新建、复制或删除当前方案后的编辑目标。</summary>
    internal ConfigProfile Current { get; private set; }

    /// <summary>共享工作副本，并在创建窗口时应用当前语言。</summary>
    internal ProfileManagerWindow(List<ConfigProfile> profiles, ConfigProfile current)
    {
        _profiles = profiles;
        Current = current;
        InitializeComponent();
        Title = Get(ProfileManage);
        Resources["New"] = Get(ProfileNew);
        Resources["Search"] = Get(ProfileSearch);
        Resources["Rename"] = Get(ProfileRename);
        Resources["Delete"] = Get(ProfileDelete);
        Resources["Copy"] = Get(ProfileCopy);
        Resources["Sort"] = Get(DragToReorder);
        Resources["Cancel"] = Get(ProfileCancel);
        Resources["Done"] = Get(ProfileOk);
        Refresh();
    }

    /// <summary>搜索、编辑和拖动后按对象重建行，区分正在编辑和正式使用的方案。</summary>
    private void Refresh()
    {
        Error.Text = "";
        Search.IsEnabled = Create.IsEnabled = _pending == null;
        var visible = _profiles.Where(p => p.name.Contains(Search.Text.Trim(), StringComparison.OrdinalIgnoreCase));
        if (_pending != null && !_profiles.Contains(_pending)) visible = visible.Append(_pending);
        var rows = visible.Select(p => new Row(p, p.name,
            p.id == ConfigManager.Instance.Config.activeProfileId ? Get(ProfileActive) : "",
            p == _pending, _pending == null, _profiles.Count > 1)).ToList();
        // 编辑行由方案身份确定，不依赖控件是否已加载、滚动出视口或仍有焦点。
        _editingRow = rows.Find(row => row.Editing);
        Rows.ItemsSource = rows;
        Rows.SelectedItem = rows.Find(r => r.Profile == (_pending ?? Current));
        if (Rows.SelectedItem != null) Rows.ScrollIntoView(Rows.SelectedItem);
    }

    /// <summary>按名称片段过滤，不改变原集合或待提交选择。</summary>
    private void Filter(object sender, TextChangedEventArgs e)
    {
        Hint.Visibility = Search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Refresh();
    }

    /// <summary>重命名沿用原对象；新增和复制先创建临时行，确认后才复制动作树。</summary>
    private void StartEdit(object sender, RoutedEventArgs e)
    {
        var button = (FrameworkElement)sender;
        var source = (button.DataContext as Row)?.Profile;
        if (button.Tag as string == "rename")
            _pending = source;
        else
        {
            Search.Clear();
            _copyFrom = source;
            var names = _profiles.Select(p => p.name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            _pending = new ConfigProfile
            {
                name = source == null ? ConfigManager.UniqueName(Get(ProfileNew), names)
                    : ConfigManager.UniqueName(source.name, names, " - " + Get(ProfileSuffix))
            };
        }
        Refresh();
    }

    /// <summary>输入框进入可见树后全选，便于直接替换默认名称。</summary>
    private void FocusName(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is not true) return;
        var input = (TextBox)sender;
        input.Focus();
        input.SelectAll();
    }

    /// <summary>确认行内名称；校验失败时保留输入，避免丢失尚未提交的名称。</summary>
    private void Accept(object sender, RoutedEventArgs e)
    {
        if (_pending == null) return;
        var name = _editingRow?.DraftName.Trim() ?? string.Empty;
        if (name.Length is < 1 or > 32 || name.Any(char.IsControl) ||
            _profiles.Any(p => p != _pending && string.Equals(p.name, name, StringComparison.OrdinalIgnoreCase)))
        {
            Error.Text = Get(ProfileInvalid);
            return;
        }

        _pending.name = name;
        if (!_profiles.Contains(_pending))
        {
            if (_copyFrom != null)
                _pending.buttons = _copyFrom.buttons.Select(ConfigManager.Instance.CopyTree).ToList();
            _profiles.Add(_pending);
            Current = _pending;
        }
        CancelEdit(sender, e);
    }

    /// <summary>结束行编辑并清除临时引用，取消时不触碰原树。</summary>
    private void CancelEdit(object sender, RoutedEventArgs e)
    {
        _pending = _copyFrom = null;
        Refresh();
    }

    /// <summary>以真实顺序决定删除后的回退目标，不使用筛选结果行号。</summary>
    private void Remove(object sender, RoutedEventArgs e)
    {
        if (_profiles.Count <= 1 || ((FrameworkElement)sender).DataContext is not Row row) return;
        if (System.Windows.MessageBox.Show(this, Format(ProfileRemove, row.Name), Get(ProfileDelete),
            MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        var index = _profiles.IndexOf(row.Profile);
        _profiles.RemoveAt(index);
        if (row.Profile == Current) Current = _profiles[Math.Min(index, _profiles.Count - 1)];
        Refresh();
    }

    /// <summary>仅从手柄记录抓取起点。</summary>
    private void Grab(object sender, MouseButtonEventArgs e)
    {
        if (_pending == null) _grab = e.GetPosition(Rows);
    }

    /// <summary>超过系统阈值后拖动手柄对应的方案。</summary>
    private void Drag(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) _grab = null;
        if (_grab == null || Math.Abs(e.GetPosition(Rows).Y - _grab.Value.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        _grab = null;
        var row = (Row)((FrameworkElement)sender).DataContext;
        System.Windows.DragDrop.DoDragDrop(Rows, row.Profile, System.Windows.DragDropEffects.Move);
    }

    /// <summary>按目标行上下半区插入，未显示的其他方案相对顺序不变。</summary>
    private void DropRow(object sender, System.Windows.DragEventArgs e)
    {
        if (_pending != null || e.Data.GetData(typeof(ConfigProfile)) is not ConfigProfile source ||
            !_profiles.Contains(source) || ItemsControl.ContainerFromElement(Rows, e.OriginalSource as DependencyObject)
                is not ListBoxItem { Content: Row target } item || source == target.Profile) return;
        _profiles.Remove(source);
        _profiles.Insert(_profiles.IndexOf(target.Profile) + (e.GetPosition(item).Y >= item.ActualHeight / 2 ? 1 : 0), source);
        Refresh();
    }

    /// <summary>回车确认输入，退出键优先取消编辑。</summary>
    private void OnKey(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _pending != null) CancelEdit(sender, e);
        else if (e.Key == Key.Escape) Close();
        else if (e.Key == Key.Enter && _pending != null) Accept(sender, e);
        else return;
        e.Handled = true;
    }

    /// <summary>完成时校验未提交的行，名称有误则留在管理窗口。</summary>
    private void Finish(object sender, RoutedEventArgs e)
    {
        if (_pending != null) Accept(sender, e);
        if (_pending == null) Close();
    }

    /// <summary>无边框窗口允许通过标题区移动。</summary>
    private void MoveWindow(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }
}
