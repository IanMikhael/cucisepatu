namespace MyKicksBuddy.Models.Tracking;

public sealed class CustomerReceiptViewModel
{
    public TrackingDetailViewModel Detail { get; init; } = new();
    public string CustomerPhone { get; init; } = "Belum tercatat";
    public bool IsDevelopment { get; init; } = true;
}
