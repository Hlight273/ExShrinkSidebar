using ExShrinkSidebar.Models;
using ExShrinkSidebar.Platform;
using System.IO;
using static ExShrinkSidebar.Localization.UiTextCatalog;
using MessageBox = System.Windows.MessageBox;

namespace ExShrinkSidebar.Services;

/// <summary>桌面布局会话在应用调度线程变更，启动和发现留在后台；不持有按钮及主窗。</summary>
internal static class DesktopLayoutManager
{
    /// <summary>所有者绑定的目标和来源，仅显式关联允许共用。</summary>
    internal sealed record Slot(DesktopWindowConfig Step, DesktopWindow Window, bool Created)
    {
        // 收起打断首次排布时，下次恢复必须重新完成定位。
        internal bool PendingPlacement;
    }
    /// <summary>按正式根节点维护运行意图，避免将迟到结果当成新的激活命令。</summary>
    internal sealed class Session(ButtonConfig root)
    {
        internal ButtonConfig Root = root;
        internal readonly Dictionary<Guid,Slot> Slots = [];
        internal readonly Dictionary<Guid,string> Errors = [];
        internal bool Busy, Wanted, Resume, Restoring;
        internal long Revision;
        internal CollapsePolicy Policy;
        internal int Total => Root.desktopLayout!.Windows.Count;
        internal int Visible => Slots.Values.Count(s=>s.Window.Showing);
        internal string Status => Get(Errors.Count>0?"WsError":Busy?(Restoring?"WsResume":"WsBusy"):!Slots.Values.Any(s=>s.Window.Verified)?"WsOff":
            !Wanted||Visible==0?"WsCollapsed":Visible==Total?"WsVisible":"WsError")+$"  {Visible}/{Total}";
    }

    // 根 ID 已由配置管理器在所有方案中统一预留，方案 ID 防止重新载入时误接管。
    internal static readonly Dictionary<(Guid Profile,long Root),Session> Sessions = [];
    // 同路径请求可能竞争同一候选；不同目录不必等待对方完成外壳登记。
    private static readonly Dictionary<string,Task> Discovery = new(StringComparer.OrdinalIgnoreCase);
    private static bool stopping;


    /// <summary>仅收起当前独占的窗口；切换时先保护下一桌面布局声明的共享目标。</summary>
    private static void Collapse(Session session, CollapsePolicy policy,ButtonConfig? next=null)
    {
        session.Wanted=false;
        session.Resume=false;
        session.Policy=policy;
        var failures=new List<string>();
        foreach(var slot in session.Slots.Values.ToArray())
        {
            var w=slot.Window;
            if(!w.Verified) continue;
            var rules=slot.Step.Rules;
            if(Sessions.Values.Any(s=>s.Wanted && s.Slots.Values.Any(b=>b.Window==w))) continue;
            try
            {
                if(next!=null && !string.IsNullOrEmpty(rules.Share) &&
                    next.desktopLayout!.Windows.Any(b=>b.Rules.Share==rules.Share && w.Matches(b))) continue;
                if(policy!=CollapsePolicy.Hide) HiddenWindows.Restore(w);
                w.Collapse(policy);
            }
            catch(Exception ex)
            {
                session.Errors[slot.Step.Id]=ex.Message;
                failures.Add(slot.Step.Name+": "+ex.Message);
            }
        }
        if(failures.Count!=0)
            MessageBox.Show((policy==CollapsePolicy.Hide?Get("WsBlocked")+Environment.NewLine:"")+
                string.Join(Environment.NewLine,failures),session.Root.name);
    }

    /// <summary>按当前显示情况切换。只处理窗口，不执行普通动作。</summary>
    internal static async void Activate(ButtonConfig root,bool toggle=true,bool retry=false,bool arrange=false,Guid? profile=null,CollapsePolicy? collapse=null)
    {
#if DEBUG
        if(UiAcceptance.Active) return;
#endif
        if(stopping || root.Parent!=null || root.configType!=ExConfigType.DesktopLayout) return;
        var manager=ConfigManager.Instance;
        var key=(profile??manager.Config.activeProfileId,root.id);
        if(!manager.RefreshFromDisk()) return;
        // 侧边栏只允许命中点击时的活动方案；托盘命令可明确指定其他方案。
        var currentRoot=manager.Config.profiles.FirstOrDefault(p=>p.id==key.Item1)?.buttons.FirstOrDefault(b=>b.id==key.id);
        if((profile==null && manager.Config.activeProfileId!=key.Item1) ||
            currentRoot?.configType!=ExConfigType.DesktopLayout || currentRoot.desktopLayout is not {} options)
        {
            MessageBox.Show(Get("WsLayoutChanged"),root.name);
            return;
        }
        root=currentRoot;
        if(collapse.HasValue)
        {
            if(Sessions.TryGetValue(key,out var running)) Collapse(running,collapse.Value);
            return;
        }
        if(options.Windows.Count==0) { MessageBox.Show(Get("WsEmpty"),root.name); return; }
        if(!Sessions.TryGetValue(key,out var session)) Sessions[key]=session=new(root);
        if(arrange && (!session.Wanted || session.Busy)) return;
        if(retry && !session.Wanted)retry=false;
        if(toggle && options.Toggle && session.Wanted && (session.Busy || session.Total>0 && session.Visible==session.Total && session.Errors.Count==0))
        {
            Collapse(session,options.Hide?CollapsePolicy.Hide:CollapsePolicy.Minimize);
            return;
        }
        if(options.Exclusive && !arrange)
        {
            foreach(var other in Sessions.Values.ToList())
                if(other!=session && other.Wanted && other.Root.desktopLayout is {Exclusive:true} o && o.Group==options.Group)
                    Collapse(other,o.Policy==CollapsePolicy.Follow ? (o.Hide ? CollapsePolicy.Hide : CollapsePolicy.Minimize) : o.Policy,root);
        }
        bool resume = !session.Wanted;
        session.Wanted=true;
        if(session.Busy) { session.Resume |= resume; return; }
        session.Restoring=session.Slots.Values.Any(s=>s.Window.Verified);
        var revision=session.Revision;
        session.Busy=true;
        var pending=new List<Task>();
        try
        {
            foreach(var step in options.Windows)
            {
                if(stopping || session.Revision!=revision || !session.Wanted || session.Resume) break;
                if(retry&&!session.Errors.ContainsKey(step.Id)) continue;
                // 只等请求发出，身份确认与放置可并行；会话保持忙碌直到所有目标结束。
                var issued=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                pending.Add(OpenWindow(step,issued));
                await issued.Task;
            }
            await Task.WhenAll(pending);
        }
        finally { if(session.Revision==revision) session.Busy=false; }

        // 在调度线程认领目标，后台只发现候选；失败或跳过也必须放行后续请求。
        async Task OpenWindow(DesktopWindowConfig step,TaskCompletionSource issued)
        {
            try
            {
                bool failed=session.Errors.ContainsKey(step.Id);
                session.Slots.TryGetValue(step.Id,out var slot);
                bool existing=slot?.Window.Verified==true;
                if(arrange && (!existing || !slot!.Window.Showing)) return;
                session.Errors.Remove(step.Id);
                if(!existing)
                {
                    var path=Path.TrimEndingDirectorySeparator(Path.GetFullPath(step.Path.Trim()));
                    var released=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    while(Discovery.TryGetValue(path,out var previous)) await previous;
                    Discovery.Add(path,released.Task);
                    try
                    {
                        if(stopping || !Sessions.TryGetValue(key,out var ownerBefore) || ownerBefore!=session || session.Revision!=revision || !session.Wanted) return;
                        var owners=Sessions.Values.SelectMany(s=>s.Slots.Values).Where(s=>s.Window.Verified).ToList();
                        var share=step.Rules.Share;
                        // 不以同名进程或同一路径自动共享，也不能把同一布局的两个槽位指向同一窗口。
                        var shared=owners.Where(s=>share.Length>0 && s.Step.Rules.Share==share && s.Window.Matches(step))
                            .Select(s=>s.Window).Distinct().ToList();
                        if(shared.Count>1 || session.Slots.Values.Any(s=>shared.Contains(s.Window)))
                            throw new InvalidOperationException(Get("WsAmbiguous"));
                        if(shared.Count==1) slot=new(step,shared[0],false);
                        else
                        {
                            var result=await Task.Run(()=>DesktopWindow.Acquire(step,issued));
                            if(stopping || !Sessions.TryGetValue(key,out var owner) || owner!=session || session.Revision!=revision) return;
                            if(Sessions.Values.SelectMany(s=>s.Slots.Values).Any(b=>b.Window.Handle==result.Window.Handle && b.Window.Verified))
                                throw new InvalidOperationException(Get("WsAmbiguous"));
                            result.Window.Attach();
                            slot=new(step,result.Window,result.Created);
                        }
                        session.Slots[step.Id]=slot;
                    }
                    finally
                    {
                        Discovery.Remove(path);
                        released.SetResult();
                    }
                }
                issued.TrySetResult();
                if(!session.Wanted)
                {
                    var next=Sessions.Values.FirstOrDefault(s=>s.Wanted && options.Exclusive && s.Root.desktopLayout is {Exclusive:true} other && other.Group==options.Group);
                    Collapse(session,session.Policy,next?.Root);
                    return;
                }
                var target=slot!.Window;
                HiddenWindows.Restore(target);
                bool sharedTarget=Sessions.Values.Any(other=>other!=session &&
                    other.Slots.Values.Any(binding=>binding.Window==target));
                bool place=!existing || sharedTarget || options.Reapply || arrange || retry || failed || slot.PendingPlacement;
                if(place) slot.PendingPlacement=true;
                await target.Display(place?step.Layout:null, () =>
                    !stopping && session.Revision==revision && session.Wanted && !session.Resume);
                if(place && session.Revision==revision && session.Wanted && !session.Resume)
                    slot.PendingPlacement=false;
            }
            catch(Exception ex){ if(session.Revision==revision) session.Errors[step.Id]=ex.Message; }
            finally { issued.TrySetResult(); }
        }
        if(stopping || session.Revision!=revision) return;
        if(session.Resume && session.Wanted)
        {
            session.Resume=false;
            Activate(session.Root,false,profile:key.Item1);
            return;
        }
        if(session.Wanted && session.Errors.Count>0)
            MessageBox.Show(string.Join(Environment.NewLine,options.Windows
                .Where(b=>session.Errors.ContainsKey(b.Id)).Select(b=>b.Name+": "+session.Errors[b.Id])),root.name);
    }

    /// <summary>仅正式提交后撤销失效的所有权，绑定改变时阻止迟到结果重新登记。</summary>
    internal static void Reconcile(AppConfig config)
    {
        foreach(var (key,session) in Sessions.ToArray())
        {
            var root=config.profiles.FirstOrDefault(p=>p.id==key.Profile)?.buttons.FirstOrDefault(b=>b.id==key.Root);
            if(root?.configType==ExConfigType.DesktopLayout && root.desktopLayout is {} options)
            {
                var previous=session.Root.desktopLayout!;
                session.Root=root;
                var steps=options.Windows;
                if(previous.Windows.SequenceEqual(steps) && (previous with {Windows=steps})==options) continue;
                session.Revision++;
                // 旧批次只允许结束自己的等待，不能阻塞或清除新版命令的忙碌状态。
                session.Busy=false;
                session.Resume=false;
                foreach(var (id,slot) in session.Slots.ToArray())
                {
                    var step=steps.FirstOrDefault(b=>b.Id==id);
                    if(step!=null && (step with {Name=slot.Step.Name, Layout=slot.Step.Layout})==slot.Step)
                    {
                        // 仅标记真正变更的几何；收起操作不消费此标记，直到下一次定位完成。
                        session.Slots[id]=slot with
                        {
                            Step=step,
                            PendingPlacement=slot.PendingPlacement || step.Layout!=slot.Step.Layout
                        };
                        continue;
                    }
                    session.Slots.Remove(id);
                    Detach(slot.Window);
                }
                session.Errors.Clear();
            }
            else
            {
                session.Revision++;
                Sessions.Remove(key);
                foreach(var b in session.Slots.Values) Detach(b.Window);
            }
        }
    }

    /// <summary>解绑或退出时仅恢复本应用隐藏且不再被其他会话使用的窗口。</summary>
    private static void Detach(DesktopWindow w)
    {
        if(Sessions.Values.Any(s=>s.Slots.Values.Any(b=>b.Window==w))) return;
        HiddenWindows.Restore(w);
        if(!HiddenWindows.Pending(w)) w.Release();
    }

    /// <summary>退出前阻止在途回调再次收起窗口。</summary>
    internal static void Stop()
    {
        if(stopping)return;
        stopping=true;
        var windows=Sessions.Values.SelectMany(s=>s.Slots.Values).Select(s=>s.Window).Distinct().ToArray();
        Sessions.Clear();
        foreach(var w in windows) Detach(w);
        HiddenWindows.Restore();
    }
}
