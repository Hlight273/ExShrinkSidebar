using ExShrinkSidebar.Script.Core.Event;
using ExShrinkSidebar.Script.Model;
using ExShrinkSidebar.Script.Utils;
using ExShrinkSidebar.Script.Localization;
using System.Windows;

namespace ExShrinkSidebar.Script.Core
{
    /// <summary>维护唯一 Dock 的会话位置并提交有效的目标。</summary>
    public static class DockState
    {
        public static DockModel Model { get; private set; } = new()
        {
            edge = DockEdge.Left,
            screenIndex = 0
        };

        public static DockEdge CurrentEdge => Model.edge;
        public static int CurrentScreenIndex => Model.screenIndex;
        public static DockOrientation curDockOrientation =>
            ScreenHelper.getMainLayoutOrientation(CurrentEdge) == System.Windows.Controls.Orientation.Horizontal
                ? DockOrientation.Horizontal : DockOrientation.Vertical;

        internal static bool PlacementRestored { get; private set; }
        internal static bool PlacementSavePending { get; private set; }

        /// <summary>首次创建窗口时恢复有效位置，失效记录回退到默认居中。</summary>
        internal static void RestorePlacement(DockPlacement? placement)
        {
            PlacementRestored = true;
            if (placement != null && Enum.IsDefined(placement.edge))
            {
                int index = Array.FindIndex(Screen.AllScreens, screen => screen.DeviceName == placement.device);
                if (index >= 0 && !ScreenHelper.IsEdgeConnected(index, placement.edge))
                {
                    Model = new DockModel { screenIndex = index, edge = placement.edge, placement = placement };
                    return;
                }
            }

            // 失效或缺失的记录沿用默认方向，寻找仍可用的外边缘并居中。
            foreach (int index in new[] { CurrentScreenIndex }.Concat(Enumerable.Range(0, Screen.AllScreens.Length)).Distinct())
            {
                if (TryGetAvailableEdge(index, CurrentEdge, out var edge))
                {
                    Model = new DockModel { screenIndex = index, edge = edge };
                    return;
                }
            }
        }

        /// <summary>换边默认居中；首次初始化仅设置默认边。</summary>
        public static void SetEdge(DockEdge edge)
        {
            if (!Enum.IsDefined(edge) || ScreenHelper.IsEdgeConnected(CurrentScreenIndex, edge)) return;
            if (!PlacementRestored)
            {
                Model.edge = edge;
                return;
            }
            if (CurrentEdge != edge) CenterOn(CurrentScreenIndex, edge);
        }

        /// <summary>换屏优先沿用原边，其次选择第一个可用边。</summary>
        public static void SetScreenIndex(int index)
        {
            if (!ScreenHelper.IsValidScreenIndex(index) || CurrentScreenIndex == index) return;
            if (TryGetAvailableEdge(index, CurrentEdge, out var edge))
                CenterOn(index, edge);
        }

        /// <summary>按目标尺寸计算居中偏移后提交位置。</summary>
        internal static void CenterOn(int index, DockEdge edge)
        {
            if (!ScreenHelper.IsValidScreenIndex(index) || ScreenHelper.IsEdgeConnected(index, edge)) return;
            var screen = ScreenHelper.GetScreen(index);
            var layout = DockLayout.Calculate(screen, edge, ConfigManager.Instance.Config.Active.buttons.Count);
            Commit(new DockPlacement(screen.DeviceName, edge, layout.CenterOffsetDip, true));
        }

        /// <summary>松手前重新验证设备与边，一次发布完整状态。</summary>
        internal static bool Commit(DockPlacement placement)
        {
            int index = Array.FindIndex(Screen.AllScreens, screen => screen.DeviceName == placement.device);
            if (index < 0 || !Enum.IsDefined(placement.edge) || ScreenHelper.IsEdgeConnected(index, placement.edge)
                || !double.IsFinite(placement.offsetDip)) return false;

            placement = placement with { offsetDip = Math.Max(0, placement.offsetDip), autoCenter = placement.autoCenter ?? false };
            var oldModel = Model;
            Model = new DockModel { screenIndex = index, edge = placement.edge, placement = placement };
            PlacementSavePending = true;
            EVENT.emit(EventIds.ON_DOCK_MODEL_CHANGED, new DockModelArg(oldModel, Model));
            RetrySave();
            return true;
        }

        /// <summary>保存失败时位置仍由本次会话持有，允许从任一手柄菜单重试。</summary>
        internal static void RetrySave()
        {
            if (ConfigManager.Instance.UpdateAndSave(ConfigManager.Instance.Config, positionOnly: true, placement: Model.placement))
                return;
#if DEBUG
            // 自动验收检查真实写入失败及会话状态，避免原生提示阻塞无人值守运行。
            if (UiAcceptance.Automatic) return;
#endif
            System.Windows.MessageBox.Show(UiTextCatalog.Get("Ui_DockSaveFailed"), "ExShrinkSidebar",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        /// <summary>正式方案保存也可能携带会话位置，成功后清除未保存标记。</summary>
        internal static void MarkPlacementSaved(DockPlacement? placement)
        {
            if (placement == Model.placement) PlacementSavePending = false;
        }

        /// <summary>按固定顺序查找可用边，供托盘与手柄菜单共同使用。</summary>
        internal static bool TryGetAvailableEdge(int screenIndex, DockEdge preferredEdge, out DockEdge edge)
        {
            edge = preferredEdge;
            if (!ScreenHelper.IsValidScreenIndex(screenIndex)) return false;
            foreach (var candidate in new[] { preferredEdge }.Concat(Enum.GetValues<DockEdge>()))
            {
                if (!ScreenHelper.IsEdgeConnected(screenIndex, candidate))
                {
                    edge = candidate;
                    return true;
                }
            }
            return false;
        }
    }
}
