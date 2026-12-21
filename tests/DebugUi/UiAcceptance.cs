#if DEBUG
using ExShrinkSidebar.Core.Dock;
using ExShrinkSidebar.Services;
using ExShrinkSidebar.Models;
using ExShrinkSidebar.UI.Views.EditConfigView;
using ExShrinkSidebar.UI.Views.MainWindow;
using System.IO;
using System.Text.Json;
using System.Windows;
using ButtonBase = System.Windows.Controls.Primitives.ButtonBase;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ExShrinkSidebar;

/// <summary>仅 Debug 可进入的独立 WPF 验收会话，每轮独占配置、截图和报告。</summary>
internal static partial class UiAcceptance
{
    // 场景名称同时是命令行白名单和报告标识。
    private static readonly string[] Cases = ["themes", "editor", "drag", "dropdown", "profiles", "details", "dock", "layout"];
    private static readonly string Output = Path.GetFullPath(Path.Combine("artifacts", "ui-tests",
        $"{DateTime.UtcNow:yyyyMMdd-HHmmssfff}-{Environment.ProcessId}-{Guid.NewGuid():N}"));
    internal static string ConfigPath => Path.Combine(Output, "config.json");
    internal static bool Active { get; private set; }
    internal static bool Automatic { get; private set; }
    internal static int ThemeWarnings { get; set; }
    private static readonly List<string> Passed = [];
    private static readonly List<string> Notes = ["未注入物理鼠标、原生拖放或系统 Hook；仅使用当前桌面和实际 DPI。"];
    private static string stage = "startup";
    private static int finished;
    private static System.Threading.Timer? watchdog;

    /// <summary>在任何配置单例初始化之前分流；无效参数不能降级到正常启动。</summary>
    internal static void Start(App app, string[] args)
    {
        Active = true;
        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        try
        {
            Directory.CreateDirectory(Path.Combine(Output, "screenshots"));
            string[] selected = args switch
            {
                ["--ui-test"] => Cases,
                ["--ui-test", "--case", var name] when Cases.Contains(name) => [name],
                ["--ui-test", "--interactive"] => [],
                _ => throw new ArgumentException("用法：--ui-test [--interactive | --case " + string.Join('|', Cases) + "]")
            };
            Automatic = selected.Length > 0;
            if (Automatic)
            {
                // 即使界面线程被原生对话框阻塞，也能独立结束本进程。
                watchdog = new(_ => Finish(124, "自动验收超过 90 秒"), null, 90000, Timeout.Infinite);
                app.DispatcherUnhandledException += (_, e) => Finish(1, e.Exception.ToString());
            }
            var sample = new ConfigProfile
            {
                name = "Workspace",
                buttons = [
                    new() { id = 1, name = "工具组", configType = ExConfigType.Combine, logicChain = [
                        new() { id = 2, name = "文档", configType = ExConfigType.OpenFolder },
                        new() { id = 3, name = "编辑", configType = ExConfigType.Execute }] },
                    new() { id = 4, name = "Long sample title", configType = ExConfigType.Notepad },
                    new() { id = 5, name = "资源", configType = ExConfigType.OpenFolder, icon = "Asset/Resource/ButtonIcons/default.ico" }]
            };
            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(new AppConfig
            {
                activeProfileId = sample.id, profiles = [sample, new() { name = "Archive" }]
            }));
            ThemeManager.Initialize();
            DockState.SetEdge(DockEdge.Top);
            var dock = new MainWindow();
            app.MainWindow = dock;
            dock.Show();
            if (!Automatic)
            {
                app.OpenEditor();
                app.Editor!.Closed += (_, _) => app.Shutdown();
                return;
            }
            app.Dispatcher.InvokeAsync(async () =>
            {
                try
                {
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    Check(ThemeWarnings == 0, "首次启动不应产生主题警告");
                    foreach (string name in selected)
                    {
                        stage = name;
                        app.OpenEditor();
                        var editor = app.Editor!;
                        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                        await RunCase(name, editor, dock);
                        // 在真实模态循环内重复请求退出，取消后仍应能再次关闭同一份草稿。
                        if (name == "themes")
                        {
                            var cancel = app.Dispatcher.InvokeAsync(() =>
                            {
                                var prompt = app.Windows.OfType<EditorClosePrompt>().Single();
                                try
                                {
                                    app.RequestExit();
                                    app.OpenEditor();
                                    Check(editor.PendingClosePrompt == prompt && prompt.IsVisible &&
                                        app.Windows.OfType<EditorClosePrompt>().Single() == prompt, "重复退出未复用确认窗");
                                }
                                finally
                                {
                                    prompt.Close();
                                }
                            }, DispatcherPriority.ApplicationIdle);
                            app.RequestExit();
                            await cancel;
                            Check(app.Editor == editor && editor.PendingClosePrompt == null, "取消退出后未恢复编辑会话");
                        }
                        // 走真实关闭决策；草稿不同的场景选择放弃，避免污染下一轮。
                        var discard = app.Dispatcher.InvokeAsync(() =>
                        {
                            var prompt = app.Windows.OfType<EditorClosePrompt>().SingleOrDefault();
                            if (prompt != null)
                            {
                                Capture(prompt, name + "-discard");
                                Click(prompt.Discard);
                            }
                        }, DispatcherPriority.ApplicationIdle);
                        editor.Close();
                        await discard;
                        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                        Check(app.Editor == null, "编辑器未关闭");
                        Passed.Add(name);
                    }
                    Finish(0, null);
                }
                catch (Exception ex) { Finish(1, ex.ToString()); }
            });
        }
        catch (Exception ex) { Finish(2, ex.ToString()); }
    }

    /// <summary>统一处理超时、失败和成功，失败时不再进入可阻塞的保存提示。</summary>
    private static void Finish(int code, string? error)
    {
        if (Interlocked.Exchange(ref finished, 1) != 0) return;
        watchdog?.Dispose();
        try
        {
            var report = new { code, stage, passed = Passed, error, notes = Notes,
                screenshots = Directory.GetFiles(Path.Combine(Output, "screenshots"), "*.png").Select(Path.GetFileName) };
            File.WriteAllText(Path.Combine(Output, "report.json"), JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
            File.WriteAllText(Path.Combine(Output, "summary.md"),
                $"# WPF 验收（退出码 {code}）\n\n已通过：{string.Join(", ", Passed)}\n\n{error}\n\n{string.Join("\n", Notes)}\n");
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); code = 2; }
        Environment.Exit(code);
    }

    /// <summary>失败时保留断言位置和场景，避免误把截图生成视为交互成功。</summary>
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    /// <summary>只在已加载且可用的操作入口派发点击，验证实际事件绑定。</summary>
    private static void Click(ButtonBase button)
    {
        button.UpdateLayout();
        Check(button.IsVisible && button.IsEnabled && button.ActualWidth > 0, $"按钮不可用：{button.Name} {button.ToolTip}");
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
    }

    /// <summary>按当前显示器比例渲染真实视觉树，并拒绝空白输出。</summary>
    private static void Capture(FrameworkElement view, string name)
    {
        view.UpdateLayout();
        var dpi = VisualTreeHelper.GetDpi(view);
        var image = new RenderTargetBitmap((int)Math.Ceiling(view.ActualWidth * dpi.DpiScaleX),
            (int)Math.Ceiling(view.ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        image.Render(view);
        var pixels = new int[image.PixelWidth * image.PixelHeight];
        image.CopyPixels(pixels, image.PixelWidth * 4, 0);
        Check(pixels.Any(p => p != pixels[0]), "截图为空：" + name);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var stream = File.Create(Path.Combine(Output, "screenshots", name + ".png"));
        encoder.Save(stream);
    }
}
#endif
