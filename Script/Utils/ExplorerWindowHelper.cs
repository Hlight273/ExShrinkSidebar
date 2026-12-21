using ExShrinkSidebar.Script.Model;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
// 引入 COM 组件命名空间
using SHDocVw;

namespace ExShrinkSidebar.Script.Utils
{
    public static class ExplorerWindowHelper
    {
        /// <summary>在动作后台线程复用目录窗口，或启动 Explorer 并按需等待目标窗口登记。</summary>
        public static async Task<bool> OpenFolderWithConfigAsync(string folderPath, ExplorerWindowConfig? config)
        {
            if (string.IsNullOrWhiteSpace(folderPath)) return false;

            string path;
            try
            {
                // 先解析完整路径，避免将盘符根目录变为驱动器当前目录。
                path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folderPath.Trim()));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"目录路径无法规范化：{ex.Message}");
                path = folderPath;
            }

            var target = config == null ? Rectangle.Empty : GetTargetBounds(config);
            var existing = GetExplorerWindowHandles();
            var hwnd = FindExplorerWindowByPath(path, existing);
            if (hwnd != IntPtr.Zero)
            {
                if (IsIconic(hwnd) || (config != null && IsZoomed(hwnd)))
                    ShowWindow(hwnd, SW_RESTORE);

                if (config != null)
                    SetWindowPos(hwnd, IntPtr.Zero, target.X, target.Y,
                        target.Width, target.Height, SWP_NOZORDER);
                SetForegroundWindow(hwnd);
                return true;
            }

            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            using var signal = new SemaphoreSlim(0, 1);
            IntPtr hook = IntPtr.Zero;

            // 进程外回调由注册线程的消息循环投递。只合并唤醒信号，不在界面线程调用 COM。
            WinEventProc notify = (_, _, window, objectId, childId, _, _) =>
            {
                if (objectId == 0 && childId == 0 && window != IntPtr.Zero &&
                    signal.CurrentCount == 0 && !existing.Contains(window) && IsExplorerWindow(window))
                    signal.Release();
            };

            try
            {
                if (config != null && dispatcher != null)
                {
                    hook = await dispatcher.InvokeAsync(() => SetWinEventHook(EVENT_OBJECT_CREATE,
                        EVENT_OBJECT_SHOW, IntPtr.Zero, notify, 0, 0, WINEVENT_OUTOFCONTEXT));
                }

                // 对本地目录直接请求 Shell 浏览，省去启动 explorer.exe 转发请求的开销。
                // 网络盘、特殊路径沿用原入口，避免同步探测远程目录。
                bool opened = false;
                if (Path.IsPathFullyQualified(path) && path[1] == ':' &&
                    new DriveInfo(path).DriveType == DriveType.Fixed && Directory.Exists(path))
                {
                    try
                    {
                        using var shell = Process.Start(new ProcessStartInfo(path)
                        {
                            Verb = "explore",
                            UseShellExecute = true
                        });
                        opened = true;
                    }
                    catch (System.ComponentModel.Win32Exception ex)
                    {
                        Debug.WriteLine($"系统浏览目录失败，改用资源管理器启动：{ex.Message}");
                    }
                }
                if (!opened)
                {
                    using var process = Process.Start(new ProcessStartInfo("explorer.exe")
                    {
                        ArgumentList = { path },
                        UseShellExecute = true
                    });
                }
                if (config == null) return true;

                // 新窗口的句柄通常先于 Shell 路径出现。只查询新增候选，避免反复读取旧窗口路径。
                var elapsed = Stopwatch.StartNew();
                int delay = InitialRetryMs;
                while (elapsed.ElapsedMilliseconds < PlacementTimeoutMs)
                {
                    var candidates = GetExplorerWindowHandles();
                    candidates.ExceptWith(existing);
                    hwnd = FindExplorerWindowByPath(path, candidates);
                    if (hwnd != IntPtr.Zero) break;

                    bool notified = await signal.WaitAsync(delay);
                    delay = notified ? InitialRetryMs : Math.Min(delay * 2, MaxRetryMs);
                }
                if (hwnd == IntPtr.Zero) return false;
                if (IsZoomed(hwnd)) ShowWindow(hwnd, SW_RESTORE);
                SetWindowPos(hwnd, IntPtr.Zero, target.X, target.Y, target.Width, target.Height, SWP_NOZORDER);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"打开目录或等待窗口失败：{ex.Message}");
                return false;
            }
            finally
            {
                if (hook != IntPtr.Zero)
                {
                    await dispatcher!.InvokeAsync(() => UnhookWinEvent(hook));
                    GC.KeepAlive(notify);
                }
            }

            // Explorer 可能在导航完成时恢复上次布局。仅在短期内复核一次，不持续抢占窗口。
            await Task.Delay(LayoutRecheckMs);
            if (!GetWindowRect(hwnd, out var actual)) return false;
            if (actual.Left == target.Left && actual.Top == target.Top &&
                actual.Right == target.Right && actual.Bottom == target.Bottom) return true;

            return FindExplorerWindowByPath(path, new HashSet<IntPtr> { hwnd }) == hwnd &&
                SetWindowPos(hwnd, IntPtr.Zero, target.X, target.Y, target.Width, target.Height, SWP_NOZORDER);
        }

        /// <summary>仅在候选窗口中查找目标目录，避免无关窗口的跨进程路径查询。</summary>
        private static IntPtr FindExplorerWindowByPath(string path, HashSet<IntPtr> candidates)
        {
            if (candidates.Count == 0) return IntPtr.Zero;

            ShellWindows? windows = null;
            try
            {
                windows = new ShellWindows();
                int count = windows.Count;
                for (int i = count - 1; i >= 0; i--)
                {
                    InternetExplorer? window = null;
                    try
                    {
                        window = windows.Item(i) as InternetExplorer;
                        if (window == null) continue;
                        var hwnd = (IntPtr)window.HWND;
                        if (!candidates.Contains(hwnd)) continue;

                        // LocalPath 已解码，提前解码会将目录名中的井号误解析为片段。
                        if (Uri.TryCreate(window.LocationURL, UriKind.Absolute, out var uri) && uri.IsFile &&
                            string.Equals(Path.TrimEndingDirectorySeparator(uri.LocalPath), path, StringComparison.OrdinalIgnoreCase))
                            return hwnd;
                    }
                    catch (COMException ex)
                    {
                        Debug.WriteLine($"窗口尚未登记或已关闭：{ex.Message}");
                    }
                    finally
                    {
                        if (window != null) Marshal.ReleaseComObject(window);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"查询资源管理器窗口失败：{ex.Message}");
            }
            finally
            {
                if (windows != null) Marshal.ReleaseComObject(windows);
            }
            return IntPtr.Zero;
        }

        /// <summary>收集现有资源管理器顶层窗口，用于启动前复用和启动后筛选。</summary>
        private static HashSet<IntPtr> GetExplorerWindowHandles()
        {
            var handles = new HashSet<IntPtr>();
            EnumWindows((hwnd, lParam) =>
            {
                if (IsExplorerWindow(hwnd))
                {
                    handles.Add(hwnd);
                }
                return true;
            }, IntPtr.Zero);
            return handles;
        }

        /// <summary>按第一块屏幕边界和默认半屏规则预计算位置及尺寸。</summary>
        private static Rectangle GetTargetBounds(ExplorerWindowConfig config)
        {
            // 获取屏幕尺寸
            var bounds = ScreenHelper.GetBounds(0);

            int targetWidth = config.Width > 0 ? config.Width : bounds.Width / 2;
            int targetHeight = config.Height > 0 ? config.Height : bounds.Height / 2;

            targetWidth = Math.Min(targetWidth, bounds.Width);
            targetHeight = Math.Min(targetHeight, bounds.Height);

            int targetLeft = bounds.Left;
            int targetTop = bounds.Top;

            switch (config.Corner)
            {
                case ExWindowCorner.TopRight:
                    targetLeft = bounds.Right - targetWidth;
                    break;
                case ExWindowCorner.BottomLeft:
                    targetTop = bounds.Bottom - targetHeight;
                    break;
                case ExWindowCorner.BottomRight:
                    targetLeft = bounds.Right - targetWidth;
                    targetTop = bounds.Bottom - targetHeight;
                    break;
            }

            return new Rectangle(targetLeft, targetTop, targetWidth, targetHeight);
        }

        /// <summary>按窗口类排除不属于资源管理器的顶层窗口。</summary>
        private static bool IsExplorerWindow(IntPtr hwnd)
        {
            var className = new StringBuilder(256);
            GetClassName(hwnd, className, className.Capacity);
            var cls = className.ToString();
            return cls == "CabinetWClass" || cls == "ExploreWClass";
        }

        #region P/Invoke

        // 保持原有约五秒的查找预算，单次跨进程调用耗时由系统决定。
        private const int PlacementTimeoutMs = 5000;
        // 路径尚未登记时从约一帧开始重试，窗口事件会重置间隔。
        private const int InitialRetryMs = 16;
        // 限制慢启动期间的窗口枚举频率。
        private const int MaxRetryMs = 160;
        // 首次定位后留给资源管理器恢复布局的时间，不延迟首次定位。
        private const int LayoutRecheckMs = 80;
        // 监听创建事件。
        private const uint EVENT_OBJECT_CREATE = 0x8000;
        // 显示事件是监听区间的上界。
        private const uint EVENT_OBJECT_SHOW = 0x8002;
        // 在本进程的注册线程接收通知。
        private const uint WINEVENT_OUTOFCONTEXT = 0;

        private delegate void WinEventProc(IntPtr hook, uint eventType, IntPtr hwnd,
            int objectId, int childId, uint threadId, uint time);

        [DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module,
            WinEventProc callback, uint processId, uint threadId, uint flags);

        [DllImport("user32.dll")]
        private static extern bool UnhookWinEvent(IntPtr hook);

        [DllImport("user32.dll")]
        private static extern bool IsZoomed(IntPtr hwnd);

        // 原生矩形使用屏幕坐标的右下边界，而非宽高。
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out RECT bounds);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        private const int SW_RESTORE = 9;
        private const uint SWP_NOZORDER = 0x0004;

        #endregion
    }

    public class ExplorerWindowConfig
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public ExWindowCorner Corner { get; set; }
    }
}
