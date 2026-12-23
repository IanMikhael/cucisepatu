namespace MyKicksBuddy.Models.Tracking;

// IDs returned only after a matching receipt and customer phone are found.
public sealed class TrackingLookupGrant
{
    public ulong CustomerId { get; set; }
    public ulong OrderId { get; set; }
}
