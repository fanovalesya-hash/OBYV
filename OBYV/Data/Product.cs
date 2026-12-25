using System;
using System.Collections.Generic;

namespace OBYV.Data;

public partial class Product
{
    public int ProductId { get; set; }

    public int SubcategoryId { get; set; }

    public string ImagePath { get; set; } = null!;

    public string ProductName { get; set; } = null!;

    public int ManufacturerId { get; set; }

    public string Description { get; set; } = null!;

    public string Composition { get; set; } = null!;

    public decimal Price { get; set; }

    public virtual Manufacturer Manufacturer { get; set; } = null!;

    public virtual ICollection<StockItem> StockItems { get; set; } = new List<StockItem>();

    public virtual Subcategory Subcategory { get; set; } = null!;
}
