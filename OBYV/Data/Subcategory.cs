using System;
using System.Collections.Generic;

namespace OBYV.Data;

public partial class Subcategory
{
    public string SubcategoryName { get; set; } = null!;

    public int SubcategoryId { get; set; }

    public int CategoryId { get; set; }

    public virtual Category Category { get; set; } = null!;

    public virtual ICollection<Product> Products { get; set; } = new List<Product>();
}
