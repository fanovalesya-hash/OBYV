using System;
using System.Collections.Generic;

namespace OBYV.Data;

public partial class Category
{
    public string CategoryName { get; set; } = null!;

    public int CategoryId { get; set; }

    public virtual ICollection<Subcategory> Subcategories { get; set; } = new List<Subcategory>();
}
