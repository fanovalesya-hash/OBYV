using System;
using System.Collections.Generic;

namespace OBYV.Data;

public partial class Order
{
    public int OrderId { get; set; }

    public DateOnly OrderDate { get; set; }

    public int CustomerUserId { get; set; }

    public virtual User CustomerUser { get; set; } = null!;

    public virtual ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
}
