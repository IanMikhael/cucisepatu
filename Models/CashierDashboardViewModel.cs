namespace MyKicksBuddy.Models;

public sealed class CashierDashboardViewModel
{
    public long TodayTransactions { get; init; }
    public long WashingOrders { get; init; }
    public long ReadyOrders { get; init; }
    public long UnpaidOrders { get; init; }
    public IReadOnlyList<CashierOrderRow> Orders { get; init; } = Array.Empty<CashierOrderRow>();
}

public sealed class CashierOrderRow
{
    public ulong Id { get; set; }
    public string OrderCode { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string ServiceSummary { get; set; } = "";
    public string Status { get; set; } = "";
    public string PaymentStatus { get; set; } = "";
    public decimal Total { get; set; }
    public DateTime CreatedAt { get; set; }

    public string StatusLabel => Status switch
    {
        "diterima" => "Diterima",
        "dicuci" => "Dicuci",
        "siap_diambil" => "Siap Diambil",
        "selesai" => "Selesai",
        "dibatalkan" => "Dibatalkan",
        _ => Status
    };

    public string StatusClass => Status switch
    {
        "dicuci" => "k2-badge-blue",
        "siap_diambil" => "k2-badge-amber",
        "selesai" => "k2-badge-green",
        "dibatalkan" => "k2-badge-red",
        _ => "k2-badge-neutral"
    };

    public string PaymentLabel => PaymentStatus switch
    {
        "lunas" => "Lunas",
        "belum_bayar" => "Belum Bayar",
        "expired" => "Kedaluwarsa",
        _ => PaymentStatus
    };

    public string PaymentClass => PaymentStatus switch
    {
        "lunas" => "k2-badge-green",
        "belum_bayar" or "expired" => "k2-badge-red",
        _ => "k2-badge-neutral"
    };
}

public sealed class StaffOrderQueueViewModel
{
    public IReadOnlyList<CashierOrderRow> Orders { get; init; } = Array.Empty<CashierOrderRow>();
    public string Search { get; init; } = "";
    public string StatusFilter { get; init; } = "all";
    public long TotalCount { get; init; }
    public int PageSize { get; init; } = 6;
    public int Page { get; init; } = 1;
    public int TotalPages { get; init; } = 1;
    public bool HasNext { get; init; }

    public long FirstItem => Orders.Count == 0 ? 0 : ((long)Page - 1) * PageSize + 1;
    public long LastItem => Orders.Count == 0 ? 0 : FirstItem + Orders.Count - 1;
}
