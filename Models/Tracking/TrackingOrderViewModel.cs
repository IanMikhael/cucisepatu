namespace MyKicksBuddy.Models.Tracking;

public class TrackingOrderViewModel
{
    public ulong OrderId { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string PaymentStatus { get; set; } = string.Empty;

    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public string? CashierName { get; set; }
    public string? PaymentMethod { get; set; }

    public decimal Total { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? PaymentExpiresAt { get; set; }

    public bool PaymentDeadlinePassed { get; set; }

    public List<TrackingItemModel> Items { get; set; } = new();

    public List<TrackingStatusModel> StatusHistory { get; set; } = new();
}
