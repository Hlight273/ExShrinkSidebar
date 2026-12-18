using ExShrinkSidebar.Script.Core;
using ExShrinkSidebar.Script.Localization;
using ExShrinkSidebar.Script.Model;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Orientation = System.Windows.Controls.Orientation;
using Button = System.Windows.Controls.Button;
using UserControl = System.Windows.Controls.UserControl;

namespace ExShrinkSidebar.UI.Views.MainWindow;

/// <summary>正式 Dock 和镜像共用的图文内容及手柄布局。</summary>
public partial class DockChrome : UserControl
{
    private IReadOnlyList<ButtonConfig>? _buttons;
    private bool? _horizontal;

    public DockChrome()
    {
        InitializeComponent();
        UpdateLanguage();
    }

    internal IEnumerable<Button> Handles => new[] { FirstHandle, LastHandle };

    /// <summary>刷新两端手柄的提示和无障碍名称。</summary>
    internal void UpdateLanguage()
    {
        foreach (var handle in Handles)
        {
            handle.ToolTip = UiTextCatalog.Get("Ui_DockHandleHint");
            AutomationProperties.SetName(handle, UiTextCatalog.Get("Ui_DockHandle"));
        }
    }

    /// <summary>按共享计算的方向与容量呈现正式列表，镜像移动时复用既有控件。</summary>
    internal void Apply(DockLayout layout, IReadOnlyList<ButtonConfig> buttons)
    {
        if (_buttons != buttons || ButtonPanel.Children.Count != layout.Count)
        {
            _buttons = buttons;
            ButtonPanel.Children.Clear();
            foreach (var config in buttons.Take(layout.Count))
            {
                var tile = new IconButton();
                tile.SetData(config);
                tile.SetResourceReference(MarginProperty, "Margin.Dock.Entry");
                ButtonPanel.Children.Add(tile);
            }
        }

        if (_horizontal == layout.Horizontal) return;
        _horizontal = layout.Horizontal;
        var orientation = layout.Horizontal ? Orientation.Horizontal : Orientation.Vertical;
        ButtonPanel.Orientation = InnerPanel.Orientation = orientation;
        var grip = (double)FindResource("Size.Dock.Handle");
        DockPanel.SetDock(FirstHandle, layout.Horizontal ? Dock.Left : Dock.Top);
        DockPanel.SetDock(LastHandle, layout.Horizontal ? Dock.Right : Dock.Bottom);
        foreach (var handle in Handles)
        {
            handle.Width = layout.Horizontal ? grip : double.NaN;
            handle.Height = layout.Horizontal ? double.NaN : grip;
        }
    }
}
