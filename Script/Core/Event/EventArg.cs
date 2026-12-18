using ExShrinkSidebar.Script.Model;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ExShrinkSidebar.Script.Core.Event
{


    /// <summary>
    /// 无参数事件
    /// </summary>
    public class VoidEvent : EventBase{ }

    /// <summary>
    /// Dock数据更新
    /// </summary>
    public class DockModelArg : EventBase { 
        public DockModel oldModel { get; set; }
        public DockModel newModel { get; set; }
        public DockModelArg(DockModel oldModel, DockModel newModel)
        {
            this.oldModel = oldModel;
            this.newModel = newModel;
        }
    }

    /// <summary>
    /// 配置节点事件参数
    /// </summary>
    public class ConfigNodeEventArg : EventBase<ButtonConfig>
    {
        // 用于标识是哪个父节点下的子节点变化，方便刷新列表
        public long ParentId { get; set; }
    }

    public class ConfigNodeReorderEventArg : EventBase
    {
        public required ButtonConfig DragNode { get; set; }
        public required ButtonConfig TargetNode { get; set; }
        public bool InsertAfter { get; set; }
    }

    public class LanguageChangedEventArg : EventBase
    {
        public required string CultureName { get; set; }
    }

    public class ConfigSavedEventArg : EventBase
    {
    }

    /// <summary>
    ///测试
    /// </summary>
    public class TestArg
    {
        public bool IsCollapsed { get; set; }
        public double Width { get; set; }
        public string? Mode { get; set; }  // 未指定时为空，可选 normal、mini、hidden。
    }
}
