namespace MyKicksBuddy.Models.Tracking;

public class TrackingDetailViewModel
{
    public string OrderCode { get; init; } = string.Empty;

    public string CreatedAtLabel { get; init; } = string.Empty;

    public string StatusLabel { get; init; } = string.Empty;

    public string StatusBadgeClass { get; init; } = string.Empty;

    public string PaymentLabel { get; init; } = string.Empty;

    public string PaymentBadgeClass { get; init; } = string.Empty;

    public string TotalLabel { get; init; } = string.Empty;

    public string? PaymentDeadlineLabel { get; init; }

    public bool IsCancelled { get; init; }

    public IReadOnlyList<TrackingTimelineStepViewModel> Timeline
        { get; init; } = Array.Empty<TrackingTimelineStepViewModel>();

    public IReadOnlyList<TrackingItemDisplayModel> Items
        { get; init; } = Array.Empty<TrackingItemDisplayModel>();
}
