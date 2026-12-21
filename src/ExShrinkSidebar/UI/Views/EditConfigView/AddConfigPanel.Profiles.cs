using ExShrinkSidebar.Services;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ExShrinkSidebar.Core.Events;
using ExShrinkSidebar.Models;
using static ExShrinkSidebar.Localization.UiTextCatalog;
using MenuItem = System.Windows.Controls.MenuItem;

namespace ExShrinkSidebar.UI.Views.EditConfigView;

public partial class AddConfigPanel
{
    // 展开状态留在草稿节点，另存各方案的滚动位置与选中项，不持有旧视图。
    private readonly Dictionary<Guid, (double X, double Y)> _offsets = [];
    private readonly Dictionary<Guid, long> _selected = [];
    private Border? _highlight;

    /// <summary>比较持久化内容，排除展开、焦点与滚动等临时状态。</summary>
    private string Caption(ConfigProfile profile)
    {
        var saved = ConfigManager.Instance.Config;
        var original = saved.profiles.FirstOrDefault(p => p.id == profile.id);
        var changed = original == null || JsonSerializer.Serialize(original) != JsonSerializer.Serialize(profile);
        return profile.name + (changed ? " *" : "") +
            (profile.id == saved.activeProfileId ? $"  ({Get(ProfileActive)})" : "");
    }

    /// <summary>刷新选择栏及其提示，不重建正在编辑的节点。</summary>
    private void RefreshProfileBar()
    {
        Notice.Text = JsonSerializer.Serialize(_workingConfig) == JsonSerializer.Serialize(ConfigManager.Instance.Config)
            ? "" : Get("Ui_Unsaved");
        System.Windows.Automation.AutomationProperties.SetName(Picker, Get(ProfileCurrent));
        ManageLabel.Text = Get(ProfileManage);
        SearchBox.ToolTip = Get(ProfileSearch);
        Picker.ToolTip = _workingConfig.Active.name;
        if (Picker.SelectedItem is ComboBoxItem { Tag: ConfigProfile selected } current && selected == _workingConfig.Active)
            current.Content = Caption(selected);
        else
        {
            Picker.Items.Clear();
            Picker.Items.Add(new ComboBoxItem { Tag = _workingConfig.Active, Content = Caption(_workingConfig.Active) });
            Picker.SelectedIndex = 0;
        }
    }

    /// <summary>跳过构建视图时由初值触发的文本变化。</summary>
    private void OnNodeChanged(object? sender, ConfigNodeEventArg e)
    {
        if (sender is SubConfigView { IsLoaded: true }) RefreshProfileBar();
    }

    /// <summary>每次展开均取当前草稿，搜索不改变编辑选择。</summary>
    private void OpenPicker(object? sender, EventArgs e)
    {
        Picker.Items.Clear();
        SearchBox.Clear();
        foreach (var profile in _workingConfig.profiles)
        {
            var option = new ComboBoxItem { Tag = profile, ToolTip = profile.name, Content = Caption(profile) };
            Picker.Items.Add(option);
            if (profile == _workingConfig.Active) Picker.SelectedItem = option;
        }
    }

    /// <summary>只隐藏不匹配项，过滤不改变当前选择。</summary>
    private void FilterProfiles(object sender, TextChangedEventArgs e)
    {
        foreach (ComboBoxItem item in Picker.Items)
            item.Visibility = ((ConfigProfile)item.Tag).name.Contains(SearchBox.Text.Trim(), StringComparison.OrdinalIgnoreCase)
                ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>搜索框只将焦点交给可见候选，确认后才改变当前方案。</summary>
    private void NavigateSearch(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (!Picker.IsDropDownOpen || e.Key is not (Key.Up or Key.Down or Key.Enter or Key.Escape)) return;

        e.Handled = true;
        if (e.Key != Key.Escape)
        {
            var matches = Picker.Items.Cast<ComboBoxItem>().Where(item => item.Visibility == Visibility.Visible);
            var candidate = e.Key == Key.Up ? matches.LastOrDefault() : matches.FirstOrDefault();
            if (candidate == null) return;
            if (e.Key != Key.Enter)
            {
                candidate.BringIntoView();
                candidate.Focus();
                return;
            }
            Picker.SelectedItem = candidate;
        }
        Picker.IsDropDownOpen = false;
        Picker.Focus();
    }

    /// <summary>原生下拉框负责收起，选中不同方案才切换树。</summary>
    private void ChooseProfile(object sender, SelectionChangedEventArgs e)
    {
        if (Picker.SelectedItem is ComboBoxItem { Tag: ConfigProfile profile }) SwitchDraft(profile);
    }

    /// <summary>布局完成后恢复目标树的滚动位置，避免旧树的范围影响新树。</summary>
    private void SwitchDraft(ConfigProfile profile)
    {
        if (_dragNode != null || profile.id == _workingConfig.activeProfileId) return;
        _offsets[_workingConfig.activeProfileId] = (TreeScrollViewer.HorizontalOffset, TreeScrollViewer.VerticalOffset);
        _workingConfig.activeProfileId = profile.id;
        _rootList = profile.buttons;
        RenderTree();
        TreeScrollViewer.UpdateLayout();
        var offset = _offsets.GetValueOrDefault(profile.id);
        TreeScrollViewer.ScrollToHorizontalOffset(offset.X);
        TreeScrollViewer.ScrollToVerticalOffset(offset.Y);
    }

    /// <summary>记录节点选择，在节点重新加载时恢复同一方案的选中反馈。</summary>
    internal void SelectNode(ButtonConfig node, Border row, bool restore)
    {
        var id = _workingConfig.activeProfileId;
        if (restore && _selected.GetValueOrDefault(id) != node.id) return;
        _highlight?.ClearValue(Border.BackgroundProperty);
        _selected[id] = node.id;
        _highlight = row;
        row.SetResourceReference(Border.BackgroundProperty, "Brush.Node.Selected");
    }

    /// <summary>按右键打开时的方案顺序提供其他目标，复制后不跳转。</summary>
    internal void OpenCopyMenu(ButtonConfig node, Border row)
    {
        var menu = new System.Windows.Controls.ContextMenu { PlacementTarget = row };
        menu.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "Brush.Dropdown.Popup");
        menu.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty, "Brush.Dropdown.Text");
        menu.SetResourceReference(System.Windows.Controls.Control.BorderBrushProperty, "Brush.Dropdown.PopupBorder");
        var copy = new MenuItem { Header = Get(ProfileCopyTo) };
        foreach (var target in _workingConfig.profiles.Where(p => p.id != _workingConfig.activeProfileId))
        {
            var item = new MenuItem { Header = new TextBlock { Text = target.name } };
            item.Click += (_, _) =>
            {
                target.buttons.Add(ConfigManager.Instance.CopyTree(node));
                Notice.Text = Format(ProfileCopied, target.name);
            };
            copy.Items.Add(item);
        }
        copy.IsEnabled = copy.Items.Count > 0;
        menu.Items.Add(copy);
        menu.IsOpen = true;
    }

    /// <summary>管理窗口只修改草稿，关闭后恢复存续方案的选中和滚动状态。</summary>
    private void ManageProfiles(object sender, RoutedEventArgs e)
    {
        var window = new ProfileManagerWindow(_workingConfig.profiles, _workingConfig.Active) { Owner = this };
        window.ShowDialog();
        SwitchDraft(window.Current);
        var remaining = _workingConfig.profiles.Select(p => p.id).ToHashSet();
        foreach (var id in _offsets.Keys.Where(id => !remaining.Contains(id)).ToArray()) _offsets.Remove(id);
        foreach (var id in _selected.Keys.Where(id => !remaining.Contains(id)).ToArray()) _selected.Remove(id);
        RefreshProfileBar();
    }

    /// <summary>关闭决策尚未完成时，托盘只能激活已有提示，不能再次关闭编辑器。</summary>
    internal EditorClosePrompt? PendingClosePrompt { get; private set; }

    /// <summary>关闭和托盘退出共用保存决策，失败或取消时保留编辑器。</summary>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        _workingConfig.dockPlacement = ConfigManager.Instance.Config.dockPlacement;
        if (e.Cancel || JsonSerializer.Serialize(_workingConfig) == JsonSerializer.Serialize(ConfigManager.Instance.Config)) return;
        var prompt = new EditorClosePrompt { Owner = this };
        PendingClosePrompt = prompt;
        try
        {
            // 保存失败时也可能打开模态提示，整个决策期间都要阻止关闭重入。
            e.Cancel = prompt.ShowDialog() != true ||
                (prompt.SaveRequested && !ConfigManager.Instance.UpdateAndSave(_workingConfig, draftRevision: _draftRevision));
        }
        finally
        {
            PendingClosePrompt = null;
        }
    }
}
