using System.Collections.Generic;

namespace CordycepBO4AssetExporter
{
    /// <summary>
    /// One row of the Weapons tab's Borrows pane: a gun the selected weapon borrows from, or one asset under it.
    /// Borrowed = made for that gun (left out of the export); Shared = other guns use it too (exported once to the per-type GDT).
    /// </summary>
    public sealed class BorrowNode
    {
        public string Text { get; set; }
        public string Tip { get; set; }
        public bool Borrowed { get; set; }
        public bool Shared { get; set; }
        public bool IsExpanded { get; set; }
        public List<BorrowNode> Children { get; set; }

        public BorrowNode() { Children = new List<BorrowNode>(); }
    }
}
