using System;
using System.Collections.Generic;

namespace OBYV.Data;

public partial class Manufacturer
{
    public string ManufacturerName { get; set; } = null!;

    public int ManufacturerId { get; set; }

    public virtual ICollection<Product> Products { get; set; } = new List<Product>();
}
