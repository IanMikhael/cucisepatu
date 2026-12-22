namespace MyKicksBuddy.Models.Tracking;

public sealed class CustomerHomeViewModel
{
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public List<CustomerHomeOrder> ActiveOrders { get; set; } = new();
    public List<CustomerHomeOrder> RecentOrders { get; set; } = new();
}

public sealed class CustomerHomeOrder
{
    public ulong OrderId { get; set; }
    public string OrderCode { get; set; } = "";
    public string Status { get; set; } = "";
    public string PaymentStatus { get; set; } = "";
    public string? PaymentMethod { get; set; }
    public bool PaymentDeadlinePassed { get; set; }
    public decimal Total { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<CustomerHomeItem> Items { get; set; } = new();
    public List<CustomerHomeLog> Logs { get; set; } = new();
}

public sealed class CustomerHomeItem
{
    public ulong OrderId { get; set; }
    public string ServiceName { get; set; } = "";
    public string ShoeDescription { get; set; } = "";
    public int Qty { get; set; }
    public int? EstimatedHours { get; set; }
    public int? EstimatedDurationDays { get; set; }
}

public sealed class CustomerHomeLog
{
    public ulong OrderId { get; set; }
    public string Status { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public sealed record CustomerHomeStep(string Label, string State, DateTime? Time);
