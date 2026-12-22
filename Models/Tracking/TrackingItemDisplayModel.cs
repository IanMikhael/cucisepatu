namespace MyKicksBuddy.Models.Tracking;

public class TrackingItemDisplayModel
{
    public string ServiceName { get; init; } = string.Empty;

    public string? Description { get; init; }

    public int Quantity { get; init; }
    public string QuantityAndPrice { get; init; } = string.Empty;

    public string SubtotalLabel { get; init; } = string.Empty;
}
