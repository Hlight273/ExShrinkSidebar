namespace ExShrinkSidebar.Script.Model
{
    /// <summary>
    /// UI数据模型
    /// </summary>
    public class TestModel
    {
        public int Id { get; set; }
        public string? Avatar { get; set; }
    }

    /// <summary>
    /// dock数据
    /// </summary>
    public class DockModel : ICloneable
    {
        public DockEdge edge { get; set; }
        public int screenIndex { get; set; }
        /// <summary>本次会话的有效位置，空值表示默认居中。</summary>
        public DockPlacement? placement { get; set; }

        public object Clone()
        {
            return new DockModel
            {
                edge = this.edge,
                screenIndex = this.screenIndex,
                placement = this.placement
            };
        }
    }

}
