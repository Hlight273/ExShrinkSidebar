using System.IO;
using System.Text.Json;
using static ExShrinkSidebar.Localization.UiTextCatalog;

namespace ExShrinkSidebar.Platform;

/// <summary>每个隐藏操作使用独立的原子恢复记录，不保存标题、路径及启动参数。</summary>
internal static class HiddenWindows
{
    private sealed record Entry(long Handle,int Pid,long Started,string Marker,bool Minimized);
    private static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ExShrinkBar","Recovery");

    /// <summary>必须先落盘再请求隐藏；不能登记时保持可见。</summary>
    internal static void Hide(DesktopWindow w)
    {
        if(!w.Verified || !DesktopWindow.IsWindowVisible(w.Handle)) return;
        Directory.CreateDirectory(Folder);
        string file = Path.Combine(Folder,w.Marker+".json");
        var record = new Entry(w.Handle,w.Pid,w.Started,w.Marker,DesktopWindow.IsIconic(w.Handle));
        using(var stream = File.Create(file+".tmp"))
        {
            JsonSerializer.Serialize(stream,record);
            stream.Flush(true);
        }
        File.Move(file+".tmp",file,true);
        if(!w.Verified || !DesktopWindow.ShowWindowAsync(w.Handle,0))
            throw new InvalidOperationException(Get("WsDenied"));
        // 隐藏命令是异步的，必须保留记录直到目标线程确认状态或后续恢复完成。
        if(!SpinWait.SpinUntil(()=>!DesktopWindow.IsWindowVisible(w.Handle),250))
            throw new InvalidOperationException(Get("WsBlocked"));
    }

    /// <summary>恢复单个独占目标或处理上次意外退出；未验证的记录绝不触发显示指令。</summary>
    internal static void Restore(DesktopWindow? only = null)
    {
#if DEBUG
        if (UiAcceptance.Active) return;
#endif
        if(!Directory.Exists(Folder)) return;
        try
        {
            foreach(string file in Directory.GetFiles(Folder,(only?.Marker??"ExShrinkSidebar.*")+".json"))
            {
                try
                {
                    var entry = JsonSerializer.Deserialize<Entry>(File.ReadAllBytes(file));
                    if(entry==null || entry.Marker!=Path.GetFileNameWithoutExtension(file)) continue;
                    var w = new DesktopWindow((nint)entry.Handle,entry.Pid,entry.Started,"","","",false){Marker=entry.Marker};
                    if (!w.Verified) { if (!w.Alive) File.Delete(file); continue; }
                    if (only!=null || !DesktopWindow.IsWindowVisible(w.Handle))
                    {
                        if(!DesktopWindow.ShowWindowAsync(w.Handle,entry.Minimized?7:8) ||
                           !SpinWait.SpinUntil(()=>DesktopWindow.IsWindowVisible(w.Handle),250))
                            throw new InvalidOperationException(Get("WsDenied"));
                    }
                    File.Delete(file);
                }
                catch(Exception ex){ System.Windows.MessageBox.Show(ex.Message,Get("WsRestore")); }
            }
        }
        catch(IOException ex){ System.Windows.MessageBox.Show(ex.Message,Get("WsRestore")); }
        catch(UnauthorizedAccessException ex){ System.Windows.MessageBox.Show(ex.Message,Get("WsRestore")); }
    }

    /// <summary>恢复未完成时不得删除用于重试的标识。</summary>
    internal static bool Pending(DesktopWindow window) => File.Exists(Path.Combine(Folder,window.Marker+".json"));
}
