namespace MyKicksBuddy.Models.Tracking;

public class TrackingItemModel
{
    public string ServiceName { get; set; } = string.Empty;
    public string ShoeDescription { get; set; } = string.Empty;

    public int? EstimatedHours { get; set; }
    public int? EstimatedDurationDays { get; set; }

    public int Qty { get; set; }
    public decimal Price { get; set; }
    public decimal Subtotal { get; set; }
}
