namespace MyKicksBuddy.Models.Tracking;

public class TrackingDetailViewModel
{
    public ulong OrderId { get; init; }
    public string OrderCode { get; init; } = string.Empty;

    public string CreatedAtLabel { get; init; } = string.Empty;
    public string? CustomerName { get; init; }
    public string? CashierName { get; init; }
    public string PaymentMethodLabel { get; init; } = string.Empty;
    public string PickupLabel { get; init; } = string.Empty;
    public string PickupValue { get; init; } = string.Empty;
    public string? EstimatedReadyLabel { get; init; }
    public bool IsCompleted { get; init; }
    public bool IsReady { get; init; }
    public bool IsPaid { get; init; }
    public bool IsPaymentOverdue { get; init; }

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
