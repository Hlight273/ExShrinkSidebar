using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ExShrinkSidebar.Core;
using ExShrinkSidebar.Models;
using ExShrinkSidebar.Resources;
using static ExShrinkSidebar.Localization.UiTextCatalog;
using static ExShrinkSidebar.Core.WindowLayoutEngine;
using Button=System.Windows.Controls.Button;
using CheckBox=System.Windows.Controls.CheckBox;
using TextBox=System.Windows.Controls.TextBox;
using Point=System.Windows.Point;
using Rectangle=System.Drawing.Rectangle;
using Screen=System.Windows.Forms.Screen;
using Brushes=System.Windows.Media.Brushes;
using Brush=System.Windows.Media.Brush;
using MouseEventArgs=System.Windows.Input.MouseEventArgs;
using DragEventArgs=System.Windows.DragEventArgs;
using KeyEventArgs=System.Windows.Input.KeyEventArgs;
using Cursors=System.Windows.Input.Cursors;
using MenuItem=System.Windows.Controls.MenuItem;
using LayoutMenu=System.Windows.Controls.ContextMenu;
using Image=System.Windows.Controls.Image;
using Orientation=System.Windows.Controls.Orientation;

namespace ExShrinkSidebar.UI.Views.EditConfigView;

/// <summary>布局会话只编辑声明式矩形。所有屏幕使用同一视口变换，负坐标保持相对位置。</summary>
public partial class LayoutWindow : Window
{
    internal LayoutDraft Draft {get;}
    private readonly TextBox[] inputs;
    private readonly Rectangle desktop;
    private readonly Dictionary<DesktopWindowConfig,Rect> hits=[];
    private readonly List<(Rect Bounds,int Edge)> handles=[];
    private readonly List<DesktopWindowConfig> selected;
    private DesktopWindowConfig? Single => selected.Count==1?selected[0]:null;
    private bool syncing;
    private TextBox? invalidField;
    private double zoom=1,scale=1;
    private Vector pan,origin;
    private Dictionary<DesktopWindowConfig,WindowLayout>? before;
    private Point start;
    private Vector oldPan;
    private int edge;
    private bool moved;
    private Rect? box;
    private DesktopWindowConfig? hover;
    private double? guideX,guideY;
    // 辅助线只贯穿当前目标屏的可用区，避免跨过任务栏和相邻屏。
    private Rectangle guideArea;
    // 选中色按节点编号稳定映射，全部使用主题资源。
    private readonly string[] colors=Enumerable.Range(0,6).Select(i=>"Brush.Layout.Window"+i).ToArray();
    private readonly Dictionary<string,ImageSource> icons=new(StringComparer.OrdinalIgnoreCase);

    /// <summary>绑定当前根草稿、屏幕快照及本次会话的快捷工具。</summary>
    internal LayoutWindow(ButtonConfig root)
    {
        InitializeComponent();
        Draft=new(root);
        selected=Draft.Selection;
        inputs=[Input0,Input1,Input2,Input3];
        desktop=Draft.Screens.Select(s=>s.Bounds).Aggregate(Rectangle.Union);
        Title+=" · "+root.name;
        Caption.Settings.Visibility=Visibility.Visible;
        Caption.Settings.Click+=Settings;
        syncing=true;
        Display.ItemsSource=Draft.Screens.Select((s,i)=>$"{Get("WsScreen")} {i+1} · {s.Bounds.Width} × {s.Bounds.Height}").ToArray();
        if(Draft.Items.Count>0)selected.Add(Draft.Items.Keys.First());
        var names=Get("WsAnchors").Split(';');
        var shortcut=(Style)FindResource("Layout.Shortcut");
        for(int i=0;i<9;i++)
        {
            var dot=new Border{Width=7,Height=5,HorizontalAlignment=(System.Windows.HorizontalAlignment)(i%3),
                VerticalAlignment=(VerticalAlignment)(i/3)};
            dot.SetResourceReference(Border.BackgroundProperty,"Brush.Accent");
            var frame=new Border{Width=20,Height=15,BorderThickness=new Thickness(1),Padding=new Thickness(1),Child=dot};
            frame.SetResourceReference(Border.BorderBrushProperty,"Brush.Node.Icon");
            var b=new Button{Style=shortcut,Tag=i,Content=frame,ToolTip=names[i]};
            b.Click+=FieldClick;
            Anchors.Children.Add(b);
        }
        string[] fractions=["¼","⅓","½","⅔",Get("WsFull")];
        for(int i=0;i<10;i++)
        {
            var b=new Button{Style=shortcut,Tag=i+9,Content=fractions[i%5],
                ToolTip=Get(i<5?"Ui_DetailWidth":"Ui_DetailHeight")+" · "+fractions[i%5]};
            b.Click+=FieldClick;
            Sizes.Children.Add(b);
        }
        syncing=false;
        // 点击画布或工具时也必须先验证尚在编辑的数字，避免重绘覆盖输入。
        PreviewMouseDown+=(_,ev)=>{
            if(Keyboard.FocusedElement is not TextBox input || !inputs.Contains(input) ||
                input.IsMouseOver || CancelLayout.IsMouseOver || Caption.CloseButton.IsMouseOver) return;
            Surface.Focus();
            if(invalidField!=null)ev.Handled=true;
        };
        PreviewKeyDown+=Shortcut;
        Loaded+=(_,_)=>Refresh();
    }

    /// <summary>列表与属性根据同一份选中项更新，视口调整不进入历史。</summary>
    private void Refresh()
    {
        Rows.Children.Clear();
        foreach(var (node,l) in Draft.Items)
        {
            var r=Draft.Bounds(node);
            var row=new Border { Style=(Style)FindResource("Layout.Row"), ToolTip=node.Path, AllowDrop=true };
            if(selected.Contains(node)) row.SetResourceReference(BackgroundProperty,"Brush.Option.Selected");
            var body=new DockPanel{VerticalAlignment=VerticalAlignment.Center};
            row.Child=body;
            var grip=new System.Windows.Shapes.Rectangle{OpacityMask=(System.Windows.Media.Brush)FindResource("WsGrip"),Style=(Style)FindResource("WsIcon"),
                Cursor=Cursors.SizeNS, ToolTip=Get("WsSort")};
            body.Children.Add(grip);
            var image=new Image{Source=IconFor(node)};
            image.SetResourceReference(WidthProperty,"Size.Layout.App");
            image.SetResourceReference(MarginProperty,"Margin.ActionGap");
            body.Children.Add(image);
            var dot=new System.Windows.Shapes.Ellipse{Fill=(Brush)FindResource(colors[(uint)node.Id.GetHashCode()%colors.Length]),Width=8,Height=8};
            DockPanel.SetDock(dot,Dock.Right);
            body.Children.Add(dot);
            var info=new StackPanel();
            info.Children.Add(new TextBlock{Text=node.Name, TextTrimming=TextTrimming.CharacterEllipsis});
            var subtitle=new TextBlock{Text=r.IsEmpty?Get("WsScreenMissing"):
                $"{Get("WsScreen")} {Array.FindIndex(Draft.Screens,s=>s.DeviceName==l.Device)+1} · {r.Width} × {r.Height}",
                TextTrimming=TextTrimming.CharacterEllipsis};
            subtitle.SetResourceReference(TextBlock.ForegroundProperty,"Brush.Text.Secondary");
            subtitle.SetResourceReference(TextBlock.FontSizeProperty,"FontSize.Caption");
            info.Children.Add(subtitle);
            body.Children.Add(info);
            row.MouseLeftButtonDown+=(_,ev)=>{
                if(!Keyboard.Modifiers.HasFlag(ModifierKeys.Control))selected.Clear();
                if(!selected.Remove(node))selected.Add(node);
                hover=null;
                Refresh();
                if(ev.ClickCount==2 && Single!=null) EditParameters(row,ev);
            };
            row.MouseEnter+=(_,_)=>{hover=node;Draw();};
            row.MouseLeave+=(_,_)=>{hover=null;Draw();};
            grip.MouseLeftButtonDown+=(_,ev)=>{
                ev.Handled=true;
                System.Windows.DragDrop.DoDragDrop(grip,node,System.Windows.DragDropEffects.Move);
            };
            row.Drop+=(_,ev)=>{
                if(ev.Data.GetData(typeof(DesktopWindowConfig)) is not DesktopWindowConfig source ||
                    source==node || !Draft.Items.ContainsKey(source))return;
                var prior=new Dictionary<DesktopWindowConfig,WindowLayout>(Draft.Items);
                var ordered=prior.Keys.ToList();
                ordered.Remove(source);
                ordered.Insert(ordered.IndexOf(node)+(ev.GetPosition(row).Y>=row.ActualHeight/2?1:0),source);
                Draft.Restore(ordered.ToDictionary(key=>key,key=>prior[key]));
                Draft.Commit(prior);
                Refresh();
            };
            var menu=new LayoutMenu{Style=(Style)FindResource("Dock.Menu"),ItemContainerStyle=(Style)FindResource("Dock.MenuItem")};
            row.ContextMenu=menu;
            foreach(var command in new[]{"WsParameters","WsCopy","WsDelete"})
            {
                var item=new MenuItem{Header=Get(command)};
                item.Click+=(_,ev)=>{
                    selected.Clear();
                    selected.Add(node);
                    if(command=="WsParameters"){EditParameters(row,ev);return;}
                    var prior=new Dictionary<DesktopWindowConfig,WindowLayout>(Draft.Items);
                    if(command=="WsDelete")
                    {
                        Draft.Restore(prior.Where(p=>p.Key!=node).ToDictionary());
                    }
                    else
                    {
                        var copy=node with { Id=Guid.NewGuid(), Rules=node.Rules with { Share="" } };
                        var screen=Draft.Screens.FirstOrDefault(s=>s.DeviceName==l.Device);
                        var placement=l;
                        if(screen!=null)
                        {
                            var rect=Resolve(l,screen);
                            rect.Offset(rect.Right+40>screen.WorkingArea.Right?-40:40,rect.Bottom+40>screen.WorkingArea.Bottom?-40:40);
                            placement=Store(l,screen,rect);
                        }
                        Draft.Items.Add(copy,placement);
                        selected.Clear();selected.Add(copy);
                    }
                    Draft.Commit(prior);Refresh();
                };
                menu.Items.Add(item);
            }
            Rows.Children.Add(row);
        }
        Undo.IsEnabled=Draft.Past.Count>0;Redo.IsEnabled=Draft.Future.Count>0;
        Align.IsEnabled=selected.Count>1;
        Templates.IsEnabled=selected.Count>0;
        WindowCount.Text=$"{Get("WsWindows")}   {Draft.Items.Count}";
        Notice.Text=$"{Get("WsScreen")} · {Draft.Screens.Length}     {Format("WsCount",Draft.Items.Count)}";
        UpdateFields();
        Draw();
    }

    /// <summary>数值展示保留底层原始精度，不因刷新格式化而修改配置。</summary>
    private void UpdateFields()
    {
        syncing=true;
        var node=Single;
        SelectionIcon.Source=node==null?null:IconFor(node);
        EditTarget.Visibility=node==null?Visibility.Collapsed:Visibility.Visible;
        SelectionTitle.Text=node?.Name??(selected.Count==0?Get("WsEmpty"):Format("WsSelected",selected.Count));
        Fields.Visibility=node==null?Visibility.Collapsed:Visibility.Visible;
        if(node!=null)
        {
            var l=Draft.Items[node];
            Maximized.IsChecked=l.Maximized;
            Display.SelectedIndex=Array.FindIndex(Draft.Screens,s=>s.DeviceName==l.Device);
            foreach(var input in inputs) input.IsEnabled=Display.SelectedIndex>=0;
            Pixels.IsChecked=!l.Relative; Ratio.IsChecked=l.Relative;
            double[] numbers=[l.X,l.Y,l.Width,l.Height];
            for(int i=0;i<inputs.Length;i++)
            {
                inputs[i].Tag=l.Relative?"%":"px";
                inputs[i].Text=(numbers[i]*(l.Relative?100:1)).ToString("0.##");
            }
            var r=Draft.Bounds(node);
            if(Display.SelectedIndex<0||r.IsEmpty)
            {
                UnitLabels.Text="";
                Units.Text=Get("WsScreenMissing");
            }
            else
            {
                var a=Draft.Screens[Display.SelectedIndex].WorkingArea;
                UnitLabels.Text=l.Relative?Get("WsPixelPosition")+"\n"+Get("WsPixelSize"):
                    Get("WsRelativePosition")+"\n"+Get("WsRelativeSize");
                Units.Text=l.Relative?$"X {r.X-a.X}   Y {r.Y-a.Y}\n{r.Width} × {r.Height} px":
                    $"X {(r.X-a.X)*100d/a.Width:0.##}%   Y {(r.Y-a.Y)*100d/a.Height:0.##}%\n{r.Width*100d/a.Width:0.##}% × {r.Height*100d/a.Height:0.##}%";
            }
        }
        syncing=false;
    }

    /// <summary>绘制物理屏幕、任务栏、窗口、控制点及辅助线。所有命中都基于同一变换。</summary>
    private void Draw()
    {
        if(!IsLoaded)return;
        Surface.Children.Clear();hits.Clear();handles.Clear();
        scale=Math.Max(.01,Math.Min((Surface.ActualWidth-70)/desktop.Width,(Surface.ActualHeight-95)/desktop.Height))*zoom;
        origin=new Vector((Surface.ActualWidth-desktop.Width*scale)/2-desktop.X*scale,
            (Surface.ActualHeight-desktop.Height*scale)/2-desktop.Y*scale)+pan;
        ZoomLabel.Text=$"{zoom:P0}";
        Rect Project(Rectangle r)=>new(origin.X+r.X*scale,origin.Y+r.Y*scale,r.Width*scale,r.Height*scale);
        void Place(FrameworkElement el,Rect r)
        {
            el.Width=r.Width;el.Height=r.Height;
            Canvas.SetLeft(el,r.Left);Canvas.SetTop(el,r.Top);Surface.Children.Add(el);
        }
        Brush Color(string key)=>(Brush)FindResource(key);
        foreach(var s in Draft.Screens)
        {
            var bounds=s.Bounds;
            var area=s.WorkingArea;
            var r=Project(bounds);
            var caption=$"{Get("WsScreen")} {Array.IndexOf(Draft.Screens,s)+1} · {bounds.Width} × {bounds.Height} {(s.Primary?Get("WsPrimary"):"")}";
            // 仅绘制系统实际预留的条带，自动隐藏且未占用工作区时不额外预留空间。
            foreach(var strip in new[]{
                Rectangle.FromLTRB(bounds.Left,bounds.Top,bounds.Right,area.Top),
                Rectangle.FromLTRB(bounds.Left,area.Bottom,bounds.Right,bounds.Bottom),
                Rectangle.FromLTRB(bounds.Left,area.Top,area.Left,area.Bottom),
                Rectangle.FromLTRB(area.Right,area.Top,bounds.Right,area.Bottom)})
            {
                if(strip.Width<=0 || strip.Height<=0)continue;
                var projected=Project(strip);
                string title=Format("WsTaskbar",Math.Min(strip.Width,strip.Height));
                var bar=new Border{Background=Color("Brush.Option.Selected"),BorderBrush=Color("Brush.Editor.Border"),
                    BorderThickness=new Thickness(1),ToolTip=title,ClipToBounds=true};
                var label=new TextBlock{Text=title,FontSize=(double)FindResource("FontSize.NodeHint"),
                    Foreground=Color("Brush.Text.Strong"),VerticalAlignment=VerticalAlignment.Center,
                    HorizontalAlignment=System.Windows.HorizontalAlignment.Center};
                if(strip.Height>strip.Width)label.LayoutTransform=new RotateTransform(-90);
                label.Measure(new System.Windows.Size(double.PositiveInfinity,double.PositiveInfinity));
                if(label.DesiredSize.Width+2<=projected.Width && label.DesiredSize.Height+2<=projected.Height)
                    bar.Child=label;
                else caption+=" · "+title;
                Place(bar,projected);
            }
            Place(new Border{Background=Color("Brush.Surface"),BorderThickness=new Thickness(2),BorderBrush=Color("Brush.Node.Icon")},Project(area));
            Place(new TextBlock{Text=caption,ToolTip=caption,
                TextTrimming=TextTrimming.CharacterEllipsis},new(r.X,r.Y-29,r.Width,26));
        }
        foreach(var node in Draft.Items.Keys.OrderBy(n=>selected.Contains(n)?1:0).ThenBy(n=>n==hover))
        {
            var physical=Draft.Bounds(node);
            if(physical.IsEmpty)continue;
            var r=Project(physical);
            hits[node]=r;
            var tint=Color(colors[(uint)node.Id.GetHashCode()%colors.Length]);
            var fill=tint.Clone();fill.Opacity=.23;
            bool overlaps=Draft.Items.Keys.Any(other=>other!=node && Draft.Bounds(other).IntersectsWith(physical));
            var label=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            if(r.Height>80&&r.Width>45)label.Children.Add(new Image{Source=IconFor(node),Height=(double)FindResource("Size.Layout.App")});
            if(r.Height>25)label.Children.Add(new TextBlock{Text=node.Name,TextAlignment=TextAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis});
            if(r.Height>56&&r.Width>100)label.Children.Add(new TextBlock{Text=$"{physical.Width} × {physical.Height} px",TextAlignment=TextAlignment.Center});
            var panel=new Grid{ClipToBounds=true,Background=fill};
            panel.Children.Add(new Border{VerticalAlignment=VerticalAlignment.Top,Height=Math.Min(18,r.Height*.16),Background=fill});
            panel.Children.Add(label);
            Place(new Border{Child=panel,Background=Color("Brush.Surface"),Opacity=selected.Contains(node)?.97:overlaps?.77:.93,
                BorderBrush=tint,BorderThickness=new Thickness(selected.Contains(node)||node==hover?2:1),Cursor=Cursors.SizeAll},r);
        }
        if(Single is {} selectedNode && hits.TryGetValue(selectedNode,out var frame))
        {
            for(int i=0;i<9;i++)
            {
                if(i==4)continue;
                var r=new Rect(frame.X+i%3*frame.Width/2-5,frame.Y+i/3*frame.Height/2-5,10,10);
                handles.Add((r,i));
                Place(new Border{Background=Color("Brush.Surface"),BorderBrush=Color("Brush.Accent"),BorderThickness=new Thickness(1),
                    Cursor=i switch{0 or 8=>Cursors.SizeNWSE,2 or 6=>Cursors.SizeNESW,1 or 7=>Cursors.SizeNS,_=>Cursors.SizeWE}},r);
            }
        }
        if(box.HasValue)Place(new Border{BorderBrush=Color("Brush.Accent"),BorderThickness=new Thickness(1)},box.Value);
        var guides=Project(guideArea);
        if(guideX.HasValue)Place(new Border{Background=Color("Brush.Profile.Error")},new(guideX.Value,guides.Top,1,guides.Height));
        if(guideY.HasValue)Place(new Border{Background=Color("Brush.Profile.Error")},new(guides.Left,guideY.Value,guides.Width,1));
    }

    /// <summary>单击、框选、控制点、平移共享一次鼠标捕获，右键仅交换几何。</summary>
    private void StartGesture(object sender,MouseButtonEventArgs e)
    {
        if(before!=null)return;
        Surface.Focus();
        start=e.GetPosition(Surface);oldPan=pan;moved=false;
        var under=hits.Where(p=>p.Value.Contains(start)).Select(p=>p.Key).Reverse().ToList();
        var node=under.FirstOrDefault();
        if(e.ChangedButton==MouseButton.Right)
        {
            if(node==null)return;
            var menu=new LayoutMenu{Style=(Style)FindResource("Dock.Menu"),ItemContainerStyle=(Style)FindResource("Dock.MenuItem")};
            foreach(var other in hits.Keys.Where(k=>k!=node))
            {
                var item=new MenuItem{Header=Get("WsSwap")+" · "+other.Name};
                item.Click+=(_,_)=>{
                    var prior=new Dictionary<DesktopWindowConfig,WindowLayout>(Draft.Items);
                    var a=Draft.Bounds(node);var b=Draft.Bounds(other);
                    Draft.Items[node]=Store(prior[node],Screen.FromRectangle(b),b);
                    Draft.Items[other]=Store(prior[other],Screen.FromRectangle(a),a);
                    Draft.Commit(prior);Refresh();
                };
                menu.Items.Add(item);
            }
            if(menu.Items.Count>0)menu.IsOpen=true;
            return;
        }
        // 0 至 8 对应九宫格边界，中心为移动；负值分别代表框选与平移。
        edge=handles.Where(h=>h.Bounds.Contains(start)).Select(h=>h.Edge).DefaultIfEmpty(4).First();
        if(e.ChangedButton==MouseButton.Middle)edge=-2;
        else if(edge==4)
        {
            if(node==null){edge=-1;selected.Clear();}
            else if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                if(!selected.Remove(node))selected.Add(node);
                Refresh();return;
            }
            else if(under.Count>1 && Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))
            {
                var ordered=Draft.Items.Keys.Where(under.Contains).ToList();
                int index=Single==null?-1:ordered.IndexOf(Single);
                selected.Clear();selected.Add(ordered[(index+1)%ordered.Count]);Refresh();return;
            }
            else if(!selected.Contains(node)){selected.Clear();selected.Add(node);}
        }
        if(edge>=0 && selected.Any(n=>!hits.ContainsKey(n)||Draft.Items[n].Device!=Draft.Items[selected[0]].Device))
        {Notice.Text=Get("WsSame");return;}
        before=new(Draft.Items);
        Surface.CaptureMouse();
        Refresh();
    }

    /// <summary>始终以手势开始时的快照计算偏移，避免缩放误差累积。</summary>
    private void MoveGesture(object sender,MouseEventArgs e)
    {
        if(before==null)return;
        var point=e.GetPosition(Surface);
        var delta=point-start;
        if(!moved && delta.Length<3)return;
        moved=true;
        if(edge==-2){pan=oldPan+delta;Draw();return;}
        if(edge==-1)
        {
            box=new Rect(start,point);
            selected.Clear();selected.AddRange(hits.Where(p=>p.Value.IntersectsWith(box.Value)).Select(p=>p.Key));
            UpdateFields();Draw();return;
        }
        Draft.Restore(new(before));
        guideX=guideY=null;
        int dx=(int)Math.Round(delta.X/scale),dy=(int)Math.Round(delta.Y/scale);
        var mouse=new System.Drawing.Point((int)((point.X-origin.X)/scale),(int)((point.Y-origin.Y)/scale));
        var screen=Draft.Screens.First(s=>s.DeviceName==before[selected[0]].Device);
        var a=screen.WorkingArea;
        if(selected.Count>1)
        {
            var group=selected.Select(Draft.Bounds).Aggregate(Rectangle.Union);
            dx=Math.Clamp(dx,Math.Min(0,a.Left-group.Left),Math.Max(0,a.Right-group.Right));
            dy=Math.Clamp(dy,Math.Min(0,a.Top-group.Top),Math.Max(0,a.Bottom-group.Bottom));
        }
        foreach(var node in selected)
        {
            var l=before[node];var r=Draft.Bounds(node);
            if(edge==4)
            {
                var dest=Draft.Screens.FirstOrDefault(s=>s.Bounds.Contains(mouse));
                if(dest!=null && dest!=screen && selected.Count==1)
                {
                    var target=Resolve(l,dest);
                    target.X=mouse.X-(int)(((start.X-origin.X)/scale-r.X)*target.Width/r.Width);
                    target.Y=mouse.Y-(int)(((start.Y-origin.Y)/scale-r.Y)*target.Height/r.Height);
                    r=target;screen=dest;a=screen.WorkingArea;
                }
                else r.Offset(dx,dy);
            }
            else
            {
                int left=edge%3==0?Math.Min(r.Right-160,r.Left+dx):r.Left;
                int top=edge/3==0?Math.Min(r.Bottom-100,r.Top+dy):r.Top;
                r=Rectangle.FromLTRB(Math.Max(a.X,left),Math.Max(a.Y,top),
                    edge%3==2?Math.Min(a.Right,Math.Max(left+160,r.Right+dx)):r.Right,
                    edge/3==2?Math.Min(a.Bottom,Math.Max(top+100,r.Bottom+dy)):r.Bottom);
            }
            if(Snap.IsChecked==true && !Keyboard.Modifiers.HasFlag(ModifierKeys.Alt) && selected.Count==1)
            {
                guideArea=a;
                // 先限位再找最近参考线，越过任务栏时仍标出最终贴合的内边缘。
                r=Clamp(r,a);
                var peers=before.Where(p=>p.Key!=node&&p.Value.Device==screen.DeviceName).Select(p=>Draft.Bounds(p.Key)).ToList();
                for(int axis=0;axis<2;axis++)
                {
                    int p=axis==0?r.X:r.Y, size=axis==0?r.Width:r.Height,side=axis==0?edge%3:edge/3;
                    if(side==1&&edge!=4)continue;
                    var guides=new[]{0d,.25,1d/3,.5,2d/3,.75,1d}.Select(v=>axis==0?a.X+(int)(a.Width*v):a.Y+(int)(a.Height*v))
                        .Concat(peers.SelectMany(b=>axis==0?new[]{b.Left,b.Right}:new[]{b.Top,b.Bottom}));
                    var points=edge==4?new[]{p,p+size,p+size/2}:new[]{side==0?p:p+size};
                    var match=(from g in guides from v in points orderby Math.Abs(g-v) select (g,d:g-v)).First();
                    if(Math.Abs(match.d)*scale>6)continue;
                    if(edge==4||side==0)p+=match.d;
                    if(edge!=4)size+=side==0?-match.d:match.d;
                    if(axis==0){r.X=p;r.Width=size;guideX=origin.X+match.g*scale;}
                    else{r.Y=p;r.Height=size;guideY=origin.Y+match.g*scale;}
                }
            }
            Draft.Items[node]=Store(l,screen,r);
        }
        Draw();UpdateFields();
    }

    /// <summary>松手提交一个完整手势，失捕则回滚。</summary>
    private void FinishGesture(object sender,MouseButtonEventArgs e)
    {
        if(before==null)return;
        Draft.Commit(before);before=null;
        Surface.ReleaseMouseCapture();
        box=null;guideX=guideY=null;Refresh();
    }

    /// <summary>失捕和取消均不保留未完成的坐标变化。</summary>
    private void LostGesture(object sender,MouseEventArgs e)
    {
        if(before==null)return;
        Draft.Restore(before);before=null;pan=oldPan;
        box=null;guideX=guideY=null;Refresh();
    }

    /// <summary>将拖入的窗口放到指针所在实际屏幕。</summary>
    private void ListDrop(object sender,DragEventArgs e)
    {
        if(e.Data.GetData(typeof(DesktopWindowConfig)) is not DesktopWindowConfig node||!Draft.Items.TryGetValue(node,out var l))return;
        var p=e.GetPosition(Surface)-origin;
        int x=(int)(p.X/scale),y=(int)(p.Y/scale);
        var s=Draft.Screens.FirstOrDefault(screen=>screen.Bounds.Contains(x,y));
        if(s==null)return;
        var prior=new Dictionary<DesktopWindowConfig,WindowLayout>(Draft.Items);
        var r=Resolve(l,s);
        r.X=x-r.Width/2;r.Y=y-r.Height/2;
        Draft.Items[node]=Store(l,s,r);
        selected.Clear();selected.Add(node);Draft.Commit(prior);Refresh();
    }

    /// <summary>窗口缩放后重算视口，不写回坐标。</summary>
    private void ResizeCanvas(object sender,SizeChangedEventArgs e)=>Draw();

    /// <summary>缩放只影响屏幕投影。</summary>
    private void Wheel(object sender,MouseWheelEventArgs e)
    {
        if(before==null){zoom=Math.Clamp(zoom*(e.Delta>0?1.1:.9),.25,5);Draw();}
    }

    /// <summary>编辑框回车提交当前输入。</summary>
    private void NumberKey(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Enter){Surface.Focus();e.Handled=true;}
        if(e.Key==Key.Escape)
        {
            invalidField=null;
            Refresh();
            Surface.Focus();
            e.Handled=true;
        }
    }

    /// <summary>拒绝越界输入，不用静默限位替代错误提示。</summary>
    private void NumberChanged(object sender,KeyboardFocusChangedEventArgs e)
    {
        if(syncing||Single is not {} node ||Display.SelectedIndex<0)return;
        var input=(TextBox)sender;
        if(e.NewFocus==CancelLayout)return;
        invalidField=null;
        int i=Array.IndexOf(inputs,input);
        var a=Draft.Screens[Display.SelectedIndex].WorkingArea;
        var l=Draft.Items[node];
        double[] values=[l.X,l.Y,l.Width,l.Height];
        // 未编辑时不把显示精度写回草稿，避免三等分等比例在焦点切换时漂移。
        if(input.Text==(values[i]*(l.Relative?100:1)).ToString("0.##"))return;
        bool valid=double.TryParse(input.Text,out double n)&&double.IsFinite(n)&&n>=0;
        values[i]=l.Relative?n/100:Math.Round(n);
        double w=l.Relative?a.Width:1,h=l.Relative?a.Height:1;
        if(!valid||values[2]*w<159.9999||values[3]*h<99.9999||
            (values[0]+values[2])*w>a.Width+.0001||(values[1]+values[3])*h>a.Height+.0001)
        {
            invalidField=input;
            Notice.Text=Get("WsInvalid");
            e.Handled=true;
            return;
        }
        var prior=new Dictionary<DesktopWindowConfig,WindowLayout>(Draft.Items);
        Draft.Items[node]=l with{X=values[0],Y=values[1],Width=values[2],Height=values[3],Maximized=false};
        Draft.Commit(prior);Refresh();
    }

    /// <summary>切换显示器时沿用当前单位并在目标工作区限位。</summary>
    private void DisplayChanged(object sender,SelectionChangedEventArgs e)
    {
        if(syncing||Single is not {} node||Display.SelectedIndex<0)return;
        var s=Draft.Screens[Display.SelectedIndex];var l=Draft.Items[node];
        var prior=new Dictionary<DesktopWindowConfig,WindowLayout>(Draft.Items);
        Draft.Items[node]=Store(l,s,Resolve(l,s)) with {Maximized=l.Maximized};
        Draft.Commit(prior);Refresh();
    }

    /// <summary>切换单位、最大化状态及快捷定位共用一次历史提交。</summary>
    private void FieldClick(object sender,RoutedEventArgs e)
    {
        if(Single is not {} node)return;
        var prior=new Dictionary<DesktopWindowConfig,WindowLayout>(Draft.Items);
        var l=Draft.Items[node];
        if(sender==Maximized)Draft.Items[node]=l with{Maximized=Maximized.IsChecked==true};
        else if(Display.SelectedIndex>=0)
        {
            var s=Draft.Screens[Display.SelectedIndex];var a=s.WorkingArea;var r=Draft.Bounds(node);
            if(sender==Ratio||sender==Pixels)Draft.Items[node]=Store(l with{Relative=sender==Ratio},s,Resolve(l,s)) with {Maximized=l.Maximized};
            else
            {
                int i=(int)((Button)sender).Tag;
                if(i<9){r.X=a.X+i%3*(a.Width-r.Width)/2;r.Y=a.Y+i/3*(a.Height-r.Height)/2;}
                else
                {
                    double fraction=new[]{.25,1d/3,.5,2d/3,1}[(i-9)%5];
                    if(i<14)r.Width=(int)Math.Round(a.Width*fraction);else r.Height=(int)Math.Round(a.Height*fraction);
                }
                Draft.Items[node]=Store(l,s,r);
            }
        }
        Draft.Commit(prior);Refresh();
    }

    /// <summary>列表、画布和属性共用图标缓存，避免拖动每帧重新提取图标。</summary>
    private ImageSource IconFor(DesktopWindowConfig node)
    {
        if(icons.TryGetValue(node.Path,out var cached))return cached;
        if(!node.Folder && System.IO.Path.IsPathFullyQualified(node.Path) && !node.Path.StartsWith(@"\\"))
        {
            try
            {
                using var icon=System.Drawing.Icon.ExtractAssociatedIcon(node.Path);
                if(icon!=null)
                    return icons[node.Path]=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
                        icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            }
            catch(Exception ex){ System.Diagnostics.Debug.WriteLine(ex.Message); }
        }
        return icons[node.Path]=new BitmapImage(new Uri(ResHelper.GetExConfigTypeIconPath(
            node.Folder?ExConfigType.OpenFolder:ExConfigType.Execute)));
    }

    /// <summary>设置弹层仅更新当前布局草稿，外层取消不触碰正式配置。</summary>
    private void Settings(object sender,RoutedEventArgs e)
    {
        if(new LayoutSettingsDialog(Draft){Owner=this}.ShowDialog()==true)
            Title=Get("WsLayout")+" · "+Draft.Name;
    }

    /// <summary>手工新建时以本屏居中半宽半高起步；拾取则保留真实几何。</summary>
    private void AddTarget(object sender,RoutedEventArgs e)
    {
        var menu=new LayoutMenu{Style=(Style)FindResource("Dock.Menu"),ItemContainerStyle=(Style)FindResource("Dock.MenuItem"),PlacementTarget=AddWindow};
        foreach(var command in new[]{"WsProgram","WsDirectory","WsChoose","WsAdd"})
        {
            var item=new MenuItem{Header=Get(command)};
            item.Click+=(_,ev)=>{
                if(command=="WsAdd"){CaptureWindows(sender,ev);return;}
                DesktopWindowConfig target;
                if(command=="WsChoose")
                {
                    var picker=new DesktopPicker(true){Owner=this};
                    if(picker.ShowDialog()!=true)return;
                    target=picker.Result[0];
                }
                else
                {
                    var screen=Draft.Screens.FirstOrDefault(s=>Single!=null && Draft.Items[Single].Device==s.DeviceName)
                        ?? Screen.PrimaryScreen ?? Draft.Screens[0];
                    var a=screen.WorkingArea;
                    int offset=Draft.Items.Values.Count(l=>l.Device==screen.DeviceName)%7*40;
                    var rect=new Rectangle(a.X+a.Width/4+offset,a.Y+a.Height/4+offset,a.Width/2,a.Height/2);
                    target=new(){Folder=command=="WsDirectory",Layout=Store(new(),screen,rect)};
                }
                var dialog=new LayoutTargetDialog(target){Owner=this};
                if(dialog.ShowDialog()!=true)return;
                var prior=new Dictionary<DesktopWindowConfig,WindowLayout>(Draft.Items);
                Draft.Items.Add(dialog.Result,target.Layout);
                selected.Clear();selected.Add(dialog.Result);
                Draft.Commit(prior);Refresh();
            };
            menu.Items.Add(item);
        }
        menu.IsOpen=true;
    }

    /// <summary>替换参数记录而不改变列表位置，保留此前的几何和撤销快照。</summary>
    private void EditParameters(object sender,RoutedEventArgs e)
    {
        if(Single is not {} node)return;
        var dialog=new LayoutTargetDialog(node){Owner=this};
        if(dialog.ShowDialog()!=true)return;
        var prior=new Dictionary<DesktopWindowConfig,WindowLayout>(Draft.Items);
        Draft.Restore(prior.ToDictionary(p=>p.Key==node?dialog.Result:p.Key,p=>p.Value));
        selected.Clear();selected.Add(dialog.Result);
        Draft.Commit(prior);Refresh();
    }

    /// <summary>批量捕获整步撤销，不操作真实窗口。</summary>
    private void CaptureWindows(object sender,RoutedEventArgs e)
    {
        var picker=new DesktopPicker{Owner=this};
        if(picker.ShowDialog()!=true)return;
        var prior=new Dictionary<DesktopWindowConfig,WindowLayout>(Draft.Items);
        selected.Clear();
        foreach(var node in picker.Result){Draft.Items.Add(node,node.Layout);selected.Add(node);}
        Draft.Commit(prior);Refresh();
    }

    /// <summary>工具栏只对当前屏或明确选择的同屏子集进行批量编辑。</summary>
    private void Tool(object sender,RoutedEventArgs e)
    {
        if(before!=null)return;
        if(sender==Undo||sender==Redo)
        {
            var source=sender==Undo?Draft.Past:Draft.Future;
            if(source.Count==0)return;
            (sender==Undo?Draft.Future:Draft.Past).Push(Draft.Items);
            Draft.Restore(source.Pop());
        }
        else if(sender==ListToggle) Sidebar.Visibility=Sidebar.IsVisible?Visibility.Collapsed:Visibility.Visible;
        else if(sender==Props) Inspector.Visibility=Inspector.IsVisible?Visibility.Collapsed:Visibility.Visible;
        else if(sender==Fit){pan=new();zoom=1;}
        else if(sender==ZoomIn||sender==ZoomOut)zoom=Math.Clamp(zoom+(sender==ZoomIn?.1:-.1),.25,5);
        else if(selected.Count>0)
        {
            var s=Draft.Screens.FirstOrDefault(b=>b.DeviceName==Draft.Items[selected[0]].Device);
            if(s==null || selected.Any(n=>Draft.Items[n].Device!=s.DeviceName))
            {Notice.Text=Get("WsSame");return;}
            var nodes=Draft.Items.Where(p=>p.Value.Device==s.DeviceName &&
                (selected.Count==1||selected.Contains(p.Key))).Select(p=>p.Key).ToArray();
            bool template=sender==Templates;
            var menu=new LayoutMenu{Style=(Style)FindResource("Dock.Menu"),ItemContainerStyle=(Style)FindResource("Dock.MenuItem"),PlacementTarget=(Button)sender};
            var names=Get(template?"WsLayouts":"WsAlignments").Split(';');
            for(int j=0;j<names.Length;j++)
            {
                int i=j;
                var item=new MenuItem{Header=names[i],IsEnabled=!template||nodes.Length==new[]{1,2,2,4,3,3,3,3}[i]};
                if(template)
                {
                    // 缩略图和实际分区共用同一个共边算法。
                    var preview=new Canvas{Width=72,Height=44};
                    var area=s.WorkingArea;
                    foreach(var region in LayoutDraft.Regions(area,i))
                    {
                        var tile=new Border{Width=region.Width*preview.Width/area.Width,Height=region.Height*preview.Height/area.Height,
                            BorderThickness=new Thickness(1)};
                        tile.SetResourceReference(BorderBrushProperty,"Brush.Accent");
                        tile.SetResourceReference(BackgroundProperty,"Brush.Option.Selected");
                        Canvas.SetLeft(tile,(region.X-area.X)*preview.Width/area.Width);
                        Canvas.SetTop(tile,(region.Y-area.Y)*preview.Height/area.Height);
                        preview.Children.Add(tile);
                    }
                    var header=new StackPanel{Orientation=Orientation.Horizontal};
                    header.Children.Add(preview);
                    var title=new TextBlock{Text=names[i],VerticalAlignment=VerticalAlignment.Center};
                    title.SetResourceReference(MarginProperty,"Padding.Option");
                    header.Children.Add(title);
                    item.Header=header;
                }
                item.Click+=(_,_)=>{
                    var prior=new Dictionary<DesktopWindowConfig,WindowLayout>(Draft.Items);
                    if(template)Draft.Partition(nodes,s,i);
                    else
                    {
                        var bounds=nodes.Select(Draft.Bounds).Aggregate(Rectangle.Union);
                        bool horizontal=i==4;
                        var ordered=nodes.OrderBy(n=>horizontal?Draft.Bounds(n).X:Draft.Bounds(n).Y).ToList();
                        double pos=horizontal?bounds.X:bounds.Y;
                        double gap=((horizontal?bounds.Width:bounds.Height)-ordered.Sum(n=>horizontal?Draft.Bounds(n).Width:Draft.Bounds(n).Height))/(double)(nodes.Length-1);
                        if(i>=4 && gap<0)
                        {
                            pos=horizontal?s.WorkingArea.Left:s.WorkingArea.Top;
                            gap=((horizontal?s.WorkingArea.Width:s.WorkingArea.Height)-ordered.Sum(n=>horizontal?Draft.Bounds(n).Width:Draft.Bounds(n).Height))/(double)(nodes.Length-1);
                            if(gap<0){Notice.Text=Get("WsNoSpace");return;}
                        }
                        foreach(var node in ordered)
                        {
                            var r=Draft.Bounds(node);
                            switch(i)
                            {
                                case 0:r.X=bounds.Left;break;
                                case 1:r.X=bounds.Right-r.Width;break;
                                case 2:r.Y=bounds.Top;break;
                                case 3:r.Y=bounds.Bottom-r.Height;break;
                                case 4:r.X=(int)Math.Round(pos);pos+=r.Width+gap;break;
                                case 5:r.Y=(int)Math.Round(pos);pos+=r.Height+gap;break;
                            }
                            Draft.Items[node]=Store(Draft.Items[node],s,r);
                        }
                    }
                    Draft.Commit(prior);Refresh();
                };
                menu.Items.Add(item);
            }
            menu.IsOpen=true;return;
        }
        Refresh();
    }

    /// <summary>保留文本框自身的编辑快捷键；拖拽时优先取消当前手势。</summary>
    private void Shortcut(object sender,KeyEventArgs e)
    {
        if(before!=null)
        {
            if(e.Key==Key.Escape){Surface.ReleaseMouseCapture();e.Handled=true;}
            return;
        }
        if(e.OriginalSource is TextBox)return;
        if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control)&&e.Key is Key.Z or Key.Y)
        {
            Tool(e.Key==Key.Z?Undo:Redo,e);e.Handled=true;
        }
        else if(Single is {} node && hits.ContainsKey(node)&&e.Key is Key.Up or Key.Down or Key.Left or Key.Right)
        {
            var prior=new Dictionary<DesktopWindowConfig,WindowLayout>(Draft.Items);
            var r=Draft.Bounds(node);
            r.Offset(e.Key==Key.Left?-1:e.Key==Key.Right?1:0,e.Key==Key.Up?-1:e.Key==Key.Down?1:0);
            Draft.Items[node]=Store(Draft.Items[node],Screen.FromRectangle(r),r);
            Draft.Commit(prior);Refresh();e.Handled=true;
        }
    }

    /// <summary>只向调用者交还会话，由上一级决定是否合并。</summary>
    private void Confirm(object sender,RoutedEventArgs e)
    {
        if(invalidField!=null){invalidField.Focus();return;}
        DialogResult=true;
    }
}
