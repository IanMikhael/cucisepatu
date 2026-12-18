namespace MyKicksBuddy.Models.Tracking;

public class TrackingOrderViewModel
{
    public string OrderCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string PaymentStatus { get; set; } = string.Empty;

    public decimal Total { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? PaymentExpiresAt { get; set; }

    public bool PaymentDeadlinePassed { get; set; }

    public List<TrackingItemModel> Items { get; set; } = new();

    public List<TrackingStatusModel> StatusHistory { get; set; } = new();
}
