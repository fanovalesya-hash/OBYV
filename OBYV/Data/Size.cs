using System;
using System.Collections.Generic;

namespace OBYV.Data;

public partial class Size
{
    public string SizeValue { get; set; } = null!;

    public int SizeId { get; set; }

    public virtual ICollection<StockItem> StockItems { get; set; } = new List<StockItem>();
}
