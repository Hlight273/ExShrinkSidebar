using ExShrinkSidebar.Platform;
using ExShrinkSidebar.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

namespace ExShrinkSidebar.Services
{
    public static class BtnCfgLogicRunner
    {
        /// <summary>
        /// 执行配置逻辑（入口）
        /// </summary>
        public static void Run(ButtonConfig cfg)
        {
#if DEBUG
            // 即使人工修改验收样例，也禁止将动作提交到后台队列。
            if (UiAcceptance.Active) return;
#endif
            if (cfg == null) return;
            if (cfg.configType == ExConfigType.DesktopLayout)
            {
                if (cfg.Parent == null) DesktopLayoutManager.Activate(cfg);
                return;
            }

            // Shell 和 COM 查询留在后台；等待窗口事件时不占用工作线程。
            Task.Run(() => ExecuteInternalAsync(cfg));
        }

        /// <summary>按展开顺序等待每个动作完成调用，不等待外部进程退出。</summary>
        private static async Task ExecuteInternalAsync(ButtonConfig cfg)
        {
            try
            {
                var steps = ExpandExecutionSteps(cfg);
                foreach (var step in steps)
                {
                    await DoLogicAsync(step);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"ExecuteInternal Error: {ex.Message}");
            }
        }

        public static IReadOnlyList<ButtonConfig> ExpandExecutionSteps(ButtonConfig cfg)
        {
            var result = new List<ButtonConfig>();
            AppendSteps(cfg, result);
            return result;
        }

        private static void AppendSteps(ButtonConfig cfg, List<ButtonConfig> result)
        {
            if (cfg == null) return;

            if (cfg.configType == ExConfigType.Combine)
            {
                if (cfg.logicChain == null) return;
                foreach (var child in cfg.logicChain)
                {
                    AppendSteps(child, result);
                }
                return;
            }
            result.Add(cfg);
        }

        /// <summary>调用一个叶子动作，单步失败不影响后续步骤。</summary>
        private static async Task<bool> DoLogicAsync(ButtonConfig cfg)
        {
            switch (cfg.configType)
            {
                case ExConfigType.Notepad:
                    return StartShellTarget("notepad.exe", string.Empty);
                case ExConfigType.OpenFolder:
                    return await OpenFolderAsync(cfg.arg);
                case ExConfigType.Execute:
                    return ExecuteTarget(cfg.arg);
            }
            return true;
        }

        /// <summary>从触发时的节点读取放置参数，等待本次目录打开与定位。</summary>
        private static async Task<bool> OpenFolderAsync(ButtonConfigNodeArg? arg)
        {
            var path = arg?.path ?? string.Empty;
            if (string.IsNullOrWhiteSpace(path)) return false;

            var config = arg?.windowCorner != null ? new ExplorerWindowConfig
            {
                Width = arg.windowWidth,
                Height = arg.windowHeight,
                Corner = arg.windowCorner.Value
            } : null;

            return await ExplorerWindowHelper.OpenFolderWithConfigAsync(path, config);
        }

        private static bool ExecuteTarget(ButtonConfigNodeArg arg)
        {
            var target = arg?.path ?? string.Empty;
            if (string.IsNullOrWhiteSpace(target)) return false;
            return StartShellTarget(target, arg?.arguments ?? string.Empty);
        }

        private static bool StartShellTarget(string fileName, string arguments)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments ?? string.Empty,
                    UseShellExecute = true
                });
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("StartShellTarget " + ex.Message);
                return false;
            }
        }
    }
}
