using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using ExShrinkSidebar.Models;
using ExShrinkSidebar.Platform;
using ExShrinkSidebar.Services;
using static ExShrinkSidebar.Localization.UiTextCatalog;

namespace ExShrinkSidebar.UI.Views.EditConfigView;

/// <summary>只读选择可确认的桌面目标，不在编辑期间取得控制权。</summary>
public partial class DesktopPicker : Window
{
    private sealed record Candidate(DesktopWindow Target, ImageSource? Icon, string Screen);
    private readonly bool single;
    internal List<DesktopWindowConfig> Result {get;} = [];

    /// <summary>单选用于应用参数，批量选择为布局创建独立窗口。</summary>
    internal DesktopPicker(bool single=false)
    {
        InitializeComponent();
        this.single=single;
        if(single) Options.SelectionMode=System.Windows.Controls.SelectionMode.Single;
        Loaded+=async (_,_)=>{
            Notice.Text=Get("WsBusy");
            try
            {
                var candidates=await Task.Run(()=>
                {
                    var list=new List<Candidate>();
                    foreach(var w in DesktopWindow.Discover())
                    {
                        ImageSource? image=null;
                        try
                        {
                            using var icon=System.Drawing.Icon.ExtractAssociatedIcon(w.Folder?"explorer.exe":w.PathName);
                            if(icon!=null)
                            {
                                image=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                                image.Freeze();
                            }
                        }
                        catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}
                        var screen=System.Windows.Forms.Screen.FromHandle(w.Handle);
                        list.Add(new(w,image,screen.DeviceName));
                    }
                    return list;
                });
                Options.ItemsSource=candidates;
                Notice.Text=candidates.Count==0?Get("WsMissing"):"";
                Filter(this,new());
            }
            catch(Exception ex){Notice.Text=ex.Message;}
        };
    }

    /// <summary>按标题或目标路径筛选当前快照。</summary>
    private void Filter(object sender,RoutedEventArgs e)
    {
        if(Options?.ItemsSource==null)return;
        Options.Items.Filter=o=>o is Candidate c && (c.Target.Title+" "+c.Target.PathName).Contains(Search.Text,StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>使用 WPF 鼠标捕获拾取其他应用，不注册全局钩子。</summary>
    private void StartPick(object sender,MouseButtonEventArgs e)
    {
        e.Handled=true;
        if(((UIElement)sender).CaptureMouse()) Mouse.OverrideCursor=System.Windows.Input.Cursors.Cross;
    }

    /// <summary>仅接受仍在候选集中的顶层窗口。</summary>
    private void FinishPick(object sender,MouseButtonEventArgs e)
    {
        var handle=DesktopWindow.UnderCursor;
        ((UIElement)sender).ReleaseMouseCapture();
        var item=Options.Items.OfType<Candidate>().FirstOrDefault(c=>c.Target.Handle==handle && c.Target.Alive);
        if(item==null){Notice.Text=Get("WsMissing");return;}
        Options.UnselectAll();
        Options.SelectedItem=item;
        Options.ScrollIntoView(item);
        Notice.Text="";
        e.Handled=true;
    }

    /// <summary>失捕时清除应用级准星。</summary>
    private void EndPick(object sender,System.Windows.Input.MouseEventArgs e)=>Mouse.OverrideCursor=null;

    /// <summary>按列表选择建立独立配置，不推测启动参数。</summary>
    private void Confirm(object sender,RoutedEventArgs e)
    {
        Result.Clear();
        try
        {
            foreach(Candidate item in Options.SelectedItems)
            {
                var w=item.Target;
                Result.Add(new DesktopWindowConfig
                {
                    Name=w.Title, Folder=w.Folder, Path=w.PathName,
                    Layout=w.Capture(false), Rules=new(){ClassName=w.ClassName}
                });
            }
            if(Result.Count==0){Notice.Text=Get("WsSelect");return;}
            DialogResult=true;
        }
        catch(Exception ex){Notice.Text=ex.Message;}
    }
}
