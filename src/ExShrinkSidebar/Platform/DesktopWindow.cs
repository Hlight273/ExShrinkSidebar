using ExShrinkSidebar.Core;
using ExShrinkSidebar.Models;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using SHDocVw;
using static ExShrinkSidebar.Localization.UiTextCatalog;

namespace ExShrinkSidebar.Platform;

/// <summary>一次顶层窗口发现结果；时间和进程共同限定句柄所属，目录窗口额外记录已确认路径。</summary>
internal sealed record DesktopWindow(nint Handle, int Pid, long Started, string PathName, string Title, string ClassName, bool Folder)
{
    /// <summary>窗口级标识在窗口销毁时消失，防止同一进程重新分配相同句柄。</summary>
    internal string Marker { get; init; } = "ExShrinkSidebar." + Guid.NewGuid().ToString("N");

    /// <summary>查询当前窗口是否仍属于发现时的进程。</summary>
    internal bool Alive
    {
        get
        {
            GetWindowThreadProcessId(Handle, out int pid);
            if (pid != Pid) return false;
            try { using var p = Process.GetProcessById(pid); return p.StartTime.ToFileTimeUtc() == Started; }
            catch (Exception) { return false; }
        }
    }

    /// <summary>每次管理操作均核对窗口实例，不凭旧句柄发送命令。</summary>
    internal bool Verified => Alive && GetProp(Handle, Marker) == 1;
    /// <summary>是否处于可见且未最小化状态。</summary>
    internal bool Showing => Verified && IsWindowVisible(Handle) && !IsIconic(Handle);

    /// <summary>只列出本会话可见、无所有者的普通顶层窗口，未指定类型时供拾取器列出全部。</summary>
    internal static List<DesktopWindow> Discover(bool? folders = null)
    {
        var paths = new Dictionary<nint,string?>();
        if (folders != false)
        {
            ShellWindows? shell = null;
            try
            {
                shell = new ShellWindows();
                for (int i = shell.Count-1; i>=0; i--)
                {
                    InternetExplorer? item = null;
                    try
                    {
                        item = shell.Item(i) as InternetExplorer;
                        if (item == null) continue;
                        nint h = (nint)item.HWND;
                        // 多标签共享顶层窗口时不接管整窗。
                        if (paths.ContainsKey(h)) paths[h] = null;
                        else paths[h] = Uri.TryCreate(item.LocationURL,UriKind.Absolute,out var uri) && uri.IsFile
                            ? Path.TrimEndingDirectorySeparator(uri.LocalPath) : null;
                    }
                    catch (COMException ex) { Debug.WriteLine(ex); }
                    finally { if (item != null) Marshal.ReleaseComObject(item); }
                }
            }
            finally { if (shell != null) Marshal.ReleaseComObject(shell); }
        }
        var result = new List<DesktopWindow>();
        EnumWindows((hwnd,_) =>
        {
            try
            {
                if (!IsWindowVisible(hwnd) || GetWindow(hwnd,4)!=0 || GetShellWindow()==hwnd) return true;
                GetWindowThreadProcessId(hwnd,out var pid);
                if (pid == Environment.ProcessId || pid <= 0) return true;
                var cls = new StringBuilder(256);
                GetClassName(hwnd,cls,cls.Capacity);
                bool folder = cls.ToString() is "CabinetWClass" or "ExploreWClass";
                // 目录轮询只查已登记路径的外壳窗口，避免每次都读取无关应用的主模块。
                if (folders.HasValue && folders.Value != folder || folder && paths.GetValueOrDefault(hwnd) == null)
                    return true;
                var name = new StringBuilder(512);
                if (GetWindowText(hwnd,name,name.Capacity)==0) return true;
                using var process = Process.GetProcessById(pid);
                string? path = folder ? paths.GetValueOrDefault(hwnd) : process.MainModule?.FileName;
                if (string.IsNullOrEmpty(path) || !folder && process.ProcessName.Equals("explorer",StringComparison.OrdinalIgnoreCase)) return true;
                result.Add(new(hwnd,pid,process.StartTime.ToFileTimeUtc(),path,name.ToString(),cls.ToString(),folder));
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            return true;
        },0);
        return result;
    }

    /// <summary>匹配完整目标路径及用户选择的两个附加条件。</summary>
    internal bool Matches(DesktopWindowConfig step)
    {
        var rules = step.Rules;
        return Folder == step.Folder &&
            PathName.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(step.Path.Trim())),StringComparison.OrdinalIgnoreCase) &&
            (string.IsNullOrEmpty(rules?.Title) || (rules.ExactTitle ? Title.Equals(rules.Title,StringComparison.OrdinalIgnoreCase) : Title.Contains(rules.Title,StringComparison.OrdinalIgnoreCase))) &&
            (string.IsNullOrEmpty(rules?.ClassName) || ClassName == rules.ClassName);
    }

    /// <summary>先发现后启动；始终新建不能凭单实例转发接管原窗口。</summary>
    internal static async Task<(DesktopWindow Window,bool Created)> Acquire(DesktopWindowConfig step, TaskCompletionSource issued)
    {
        bool folder = step.Folder;
        var a = step;
        if (string.IsNullOrWhiteSpace(a.Path)) throw new InvalidOperationException(Get("WsTarget"));
        var rules = a.Rules;
        var before = Discover(folder);
        var matches = before.Where(w=>w.Matches(step)).ToList();
        if (rules.Reuse != ReuseMode.New)
        {
            if (matches.Count>1) throw new InvalidOperationException(Get("WsAmbiguous"));
            if (matches.Count==1) return (matches[0],false);
            if (rules.Reuse==ReuseMode.ExistingOnly) throw new InvalidOperationException(Get("WsMissing"));
        }

        var info = folder ? new ProcessStartInfo("explorer.exe") { ArgumentList = { a.Path } }
            : new ProcessStartInfo(a.Path,a.Arguments) { WorkingDirectory = rules.Directory };
        info.UseShellExecute = true;
        using var started = Process.Start(info);
        // 外壳登记可能晚于启动请求数秒，允许下一个独立目标先发起启动。
        issued.TrySetResult();
        var time = Stopwatch.StartNew();
        while(time.Elapsed < TimeSpan.FromSeconds(5))
        {
            await Task.Delay(120);
            var found = Discover(folder).Where(w=>w.Matches(step) && !before.Any(b=>b.Handle==w.Handle)).ToList();
            if (found.Count>1) throw new InvalidOperationException(Get("WsAmbiguous"));
            if (found.Count==1)
            {
                var win = found[0];
                // 目录由系统外壳转发，不能据此推断整个资源管理器进程属于本次启动。
                return (win,!folder && started?.Id == win.Pid);
            }
        }
        throw new InvalidOperationException(Get("WsMissing"));
    }

    /// <summary>记录本次认领标识；权限不足则不继续控制。</summary>
    internal void Attach()
    {
        if (!Alive || !SetProp(Handle,Marker,1) || !Verified) throw new InvalidOperationException(Get("WsDenied"));
    }

    /// <summary>解除本次管理的句柄标识。</summary>
    internal void Release()
    {
        if (Verified) RemoveProp(Handle,Marker);
    }

    /// <summary>读取正常矩形，最大化和最小化窗口从工作区坐标还原到屏幕坐标。</summary>
    internal WindowLayout Capture(bool relative)
    {
        var placement = new Placement{Length=Marshal.SizeOf<Placement>()};
        if (!Alive || !GetWindowPlacement(Handle,ref placement) || !ReadBounds(Handle,out var bounds))
            throw new InvalidOperationException(Get("WsDenied"));
        Rectangle r = bounds;
        var screen = Screen.FromHandle(Handle);
        if (IsIconic(Handle)||IsZoomed(Handle))
        {
            r = placement.Normal;
            r.Offset(screen.WorkingArea.X-screen.Bounds.X,screen.WorkingArea.Y-screen.Bounds.Y);
        }
        return WindowLayoutEngine.Store(new(){Relative=relative},screen,r) with {Maximized=IsZoomed(Handle)};
    }

    // 同一共享窗口由后一次显示接管，旧排布不能覆盖新布局。
    private long displayVersion;

    /// <summary>等待异步还原完成，按物理矩形放置并核验；普通恢复保留用户临时位置。</summary>
    internal async Task Display(WindowLayout? layout, Func<bool> stillWanted)
    {
        if (!Verified) throw new InvalidOperationException(Get("WsDenied"));
        long version = ++displayVersion;
        if (!IsWindowVisible(Handle)) ShowWindowAsync(Handle,5);
        if (IsIconic(Handle) || layout != null && IsZoomed(Handle)) ShowWindowAsync(Handle,9);
        if (layout == null)
        {
            SetForegroundWindow(Handle);
            return;
        }

        var rect = WindowLayoutEngine.Target(layout);
        if (rect.IsEmpty) throw new InvalidOperationException(Get("WsScreenMissing"));
        // 还原和移动都是异步消息，最小化期间发送的尺寸可能被还原矩形覆盖。
        for (int i = 0; i < 20 && (!Showing || IsZoomed(Handle)); i++)
        {
            await Task.Delay(50);
            if (version != displayVersion || !stillWanted()) return;
        }
        if (!Showing || IsZoomed(Handle)) throw new InvalidOperationException(Get("WsMismatch"));

        // Explorer 初始化可能在首次定位后重新应用历史尺寸。仅在短暂稳定期内纠正，避免持续干预用户。
        const int maxPlacements = 3; // 包含首次放置，最多额外纠正两次。
        for (int attempt = 0; attempt < maxPlacements; attempt++)
        {
            if (!Verified || !SetWindowPos(Handle,0,rect.X,rect.Y,rect.Width,rect.Height,0x4014))
                throw new InvalidOperationException(Get("WsDenied"));
            if (attempt == 0) SetForegroundWindow(Handle);
            if (layout.Maximized)
            {
                ShowWindowAsync(Handle,3);
                return;
            }
            // 直接读取原始矩形，避免通过画布限位后误判为放置成功。
            await Task.Delay(attempt == 0 && Folder ? 550 : 200);
            if (version != displayVersion || !stillWanted()) return;
            if (!Showing || IsZoomed(Handle) || !ReadBounds(Handle,out var bounds))
                throw new InvalidOperationException(Get("WsMismatch"));
            if ((Rectangle)bounds == rect) return;
        }
        throw new InvalidOperationException(Get("WsMismatch"));
    }

    /// <summary>收起只作用于一个经过核验的窗口，绝不发送关闭请求。</summary>
    internal void Collapse(CollapsePolicy policy)
    {
        if (!Verified) throw new InvalidOperationException(Get("WsDenied"));
        if (policy==CollapsePolicy.Hide) HiddenWindows.Hide(this);
        else if (!ShowWindowAsync(Handle,6)) throw new InvalidOperationException(Get("WsDenied"));
    }

    /// <summary>获取鼠标下的顶层窗口，以便拾取时仅匹配已列出的候选。</summary>
    internal static nint UnderCursor => GetAncestor(WindowFromPoint(Cursor.Position),2);

    // 原生矩形的后两项是右下端点，不能直接按宽高封送。
    [StructLayout(LayoutKind.Sequential)]
    private struct Bounds
    {
        public int L,T,R,B;
        public static implicit operator Rectangle(Bounds b)=>Rectangle.FromLTRB(b.L,b.T,b.R,b.B);
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Placement
    {
        public int Length,Flags,Show;
        public Point Min,Max;
        public Bounds Normal;
    }
    private delegate bool Visitor(nint h,nint data);
    [DllImport("user32")] private static extern bool EnumWindows(Visitor visit,nint data);
    [DllImport("user32")] private static extern nint GetWindow(nint h,int type);
    [DllImport("user32")] private static extern nint GetShellWindow();
    [DllImport("user32")] private static extern nint GetAncestor(nint h,int type);
    [DllImport("user32")] private static extern nint WindowFromPoint(Point point);
    [DllImport("user32")] private static extern uint GetWindowThreadProcessId(nint h,out int pid);
    [DllImport("user32",CharSet=CharSet.Unicode)] private static extern int GetWindowText(nint h,StringBuilder text,int size);
    [DllImport("user32",CharSet=CharSet.Unicode)] private static extern int GetClassName(nint h,StringBuilder text,int size);
    [DllImport("user32",CharSet=CharSet.Unicode)] private static extern bool SetProp(nint h,string key,nint value);
    [DllImport("user32",CharSet=CharSet.Unicode)] internal static extern nint GetProp(nint h,string key);
    [DllImport("user32",CharSet=CharSet.Unicode)] internal static extern nint RemoveProp(nint h,string key);
    [DllImport("user32")] internal static extern bool IsWindowVisible(nint h);
    [DllImport("user32")] internal static extern bool IsIconic(nint h);
    [DllImport("user32")] private static extern bool IsZoomed(nint h);
    [DllImport("user32")] private static extern bool GetWindowPlacement(nint h,ref Placement placement);
    [DllImport("user32",EntryPoint="GetWindowRect")] private static extern bool ReadBounds(nint h,out Bounds rect);
    [DllImport("user32")] internal static extern bool ShowWindowAsync(nint h,int command);
    [DllImport("user32")] private static extern bool SetForegroundWindow(nint h);
    [DllImport("user32")] private static extern bool SetWindowPos(nint h,nint after,int x,int y,int width,int height,int flags);
}
