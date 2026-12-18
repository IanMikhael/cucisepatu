namespace MyKicksBuddy.Models.Tracking;

public class TrackingTimelineStepViewModel
{
    public string Label { get; init; } = string.Empty;

    public string TimestampText { get; init; } = string.Empty;

    public string StateCssClass { get; init; } = string.Empty;

    public string Marker { get; init; } = string.Empty;

    public bool IsCurrent { get; init; }
}
