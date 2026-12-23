using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ExShrinkSidebar.UI.Views.EditConfigView;

/// <summary>布局表单共用的说明按钮。Tag 保存本地化正文，弹出说明不改变表单尺寸。</summary>
public partial class LayoutHelp : System.Windows.Controls.UserControl
{
    private Window? owner;

    /// <summary>建立说明按钮，所在字段被折叠时不保留悬空气泡。</summary>
    public LayoutHelp()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => { if (!IsVisible) Bubble.IsOpen = false; };
    }

    /// <summary>只在展开期间监听宿主，避免自动捕获鼠标导致第二次点击重新打开。</summary>
    private void Toggle(object sender, RoutedEventArgs e)
    {
        if (Bubble.IsOpen) { Bubble.IsOpen = false; return; }
        owner = Window.GetWindow(this);
        if (owner == null) return;
        owner.PreviewMouseDown += Outside;
        owner.PreviewKeyDown += DismissKey;
        owner.Deactivated += Dismiss;
        owner.LocationChanged += Dismiss;
        owner.SizeChanged += Dismiss;
        owner.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(ScrollChanged));
        Bubble.HorizontalOffset = -(double)FindResource("Size.Layout.Help");
        Bubble.IsOpen = true;
    }

    /// <summary>按系统避让屏幕边缘后的实际位置确定尖角朝向和落点，兼容不同缩放比例。</summary>
    private void PositionTip(object sender, EventArgs e)
    {
        var center = Overlay.PointFromScreen(Info.PointToScreen(new System.Windows.Point(Info.ActualWidth / 2, Info.ActualHeight / 2)));
        bool above = center.Y > Overlay.ActualHeight;
        Canvas.SetLeft(Tip, Math.Clamp(center.X, 14, Overlay.ActualWidth - 14));
        Canvas.SetTop(Tip, above ? Overlay.ActualHeight - 1 : 1);
        Tip.RenderTransform = new ScaleTransform(1, above ? -1 : 1);
    }

    /// <summary>点击其他字段时收起，按钮自身由点击事件处理。</summary>
    private void Outside(object sender, MouseButtonEventArgs e)
    {
        if (!Info.IsMouseOver) Bubble.IsOpen = false;
    }

    /// <summary>优先关闭说明，避免一次 Esc 同时取消编辑。</summary>
    private void DismissKey(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape) e.Handled = true;
        Bubble.IsOpen = false;
    }

    /// <summary>滚动后原锚点失效。</summary>
    private void ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (e.VerticalChange != 0 || e.HorizontalChange != 0) Bubble.IsOpen = false;
    }

    /// <summary>宿主失活或移动时关闭独立弹层。</summary>
    private void Dismiss(object? sender, EventArgs e) => Bubble.IsOpen = false;

    /// <summary>释放当前宿主的事件订阅，防止重复打开累积处理器。</summary>
    private void Detach(object sender, EventArgs e)
    {
        if (owner == null) return;
        owner.PreviewMouseDown -= Outside;
        owner.PreviewKeyDown -= DismissKey;
        owner.Deactivated -= Dismiss;
        owner.LocationChanged -= Dismiss;
        owner.SizeChanged -= Dismiss;
        owner.RemoveHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(ScrollChanged));
        owner = null;
    }
}
