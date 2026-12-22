namespace MyKicksBuddy.Models.Tracking;

public enum CustomerHistoryFilter
{
    All,
    Active,
    Completed
}

public sealed class CustomerHistoryViewModel
{
    public string FullName { get; set; } = "";
    public CustomerHistoryFilter Filter { get; set; }
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
    public long TotalCount { get; set; }
    public List<CustomerHomeOrder> Orders { get; set; } = new();
}
