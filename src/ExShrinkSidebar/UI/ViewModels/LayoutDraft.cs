using ExShrinkSidebar.Core;
using ExShrinkSidebar.Models;
using System.Drawing;
using System.Windows.Forms;

namespace ExShrinkSidebar.UI.Views.EditConfigView;

/// <summary>窗口记录作为不可变键，编辑参数时整体替换，避免历史快照被当前输入污染。</summary>
internal sealed class LayoutDraft
{
    internal string Name;
    internal DesktopLayoutConfig Settings;
    internal Dictionary<DesktopWindowConfig,WindowLayout> Items { get; private set; }
    internal readonly Stack<Dictionary<DesktopWindowConfig,WindowLayout>> Past = new(), Future = new();
    internal readonly List<DesktopWindowConfig> Selection = [];
    internal readonly Screen[] Screens=Screen.AllScreens;

    /// <summary>布局配置与窗口列表分别持有，确认时再按列表顺序合并。</summary>
    internal LayoutDraft(ButtonConfig root)
    {
        Name=root.name;
        var layout=root.desktopLayout ?? new();
        Settings=layout with {Windows=[]};
        Items=layout.Windows.ToDictionary(w=>w,w=>w.Layout);
    }

    /// <summary>缺屏时保留原设备及几何，等待重选。</summary>
    internal Rectangle Bounds(DesktopWindowConfig step)
    {
        var l=Items[step];
        var s=Screens.FirstOrDefault(x=>x.DeviceName==l.Device);
        return s==null ? Rectangle.Empty : l.Maximized ? s.WorkingArea : WindowLayoutEngine.Resolve(l,s);
    }

    /// <summary>将一次完整操作存为历史节点，忽略仅选中和未移动的手势。</summary>
    internal void Commit(Dictionary<DesktopWindowConfig,WindowLayout> before)
    {
        if(before.SequenceEqual(Items))return;
        Past.Push(before);
        Future.Clear();
    }

    /// <summary>恢复布局及捕获项列表，排除已经撤销的选择。</summary>
    internal void Restore(Dictionary<DesktopWindowConfig,WindowLayout> state)
    {
        Items=state;
        Selection.RemoveAll(k=>!Items.ContainsKey(k));
    }

    /// <summary>仅在布局确认时替换父草稿的声明数据。</summary>
    internal void Apply(ButtonConfig root)
    {
        root.name=Name;
        root.desktopLayout=Settings with { Windows=Items.Select(p=>p.Key with { Layout=p.Value }).ToList() };
    }

    /// <summary>按窗口列表顺序放入共边分区，保证每条边只取整一次。</summary>
    internal void Partition(DesktopWindowConfig[] nodes,Screen screen,int template)
    {
        var rects=Regions(screen.WorkingArea,template);
        for(int i=0;i<nodes.Length;i++)
            Items[nodes[i]]=WindowLayoutEngine.Store(Items[nodes[i]],screen,rects[i]);
    }

    /// <summary>模板缩略图和正式排布共用分割点，按先上后左的顺序返回。</summary>
    internal static List<Rectangle> Regions(Rectangle a,int template)
    {
        var rects=new List<Rectangle>();
        int cols=template switch {1 or 3 or 4 or 5=>2,6=>3,_=>1};
        int rows=template switch {2 or 3 or 4 or 5=>2,7=>3,_=>1};
        for(int j=0;j<rows;j++)
        for(int i=0;i<cols;i++)
        {
            bool tall=template==4 && i==0 || template==5 && i==1;
            if(tall && j>0) continue;
            rects.Add(Rectangle.FromLTRB(a.X+i*a.Width/cols,a.Y+j*a.Height/rows,
                a.X+(i+1)*a.Width/cols,tall?a.Bottom:a.Y+(j+1)*a.Height/rows));
        }
        return rects;
    }
}
