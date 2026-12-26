namespace MyKicksBuddy.Models;

public static class StaffOrderWorkflow
{
    public static bool IsActive(string status) =>
        status is "diterima" or "dicuci" or "siap_diambil";

    public static string? NextStatus(string status) => status switch
    {
        "diterima" => "dicuci",
        "dicuci" => "siap_diambil",
        "siap_diambil" => "selesai",
        _ => null
    };

    public static bool CanTransition(string current, string requested, string paymentStatus)
    {
        if (!IsActive(current)) return false;
        if (requested == "selesai") return paymentStatus == "lunas";
        return NextStatus(current) == requested;
    }

    public static string Label(string status) => status switch
    {
        "diterima" => "Diterima",
        "dicuci" => "Dicuci",
        "siap_diambil" => "Siap Diambil",
        "selesai" => "Selesai",
        "dibatalkan" => "Dibatalkan",
        _ => "Belum diketahui"
    };

    public static string Badge(string status) => status switch
    {
        "dicuci" => "k2-badge-blue",
        "siap_diambil" => "k2-badge-amber",
        "selesai" => "k2-badge-green",
        "dibatalkan" => "k2-badge-red",
        _ => "k2-badge-neutral"
    };

    public static string Description(string status) => status switch
    {
        "dicuci" => "Sepatu mulai dikerjakan",
        "siap_diambil" => "Sepatu selesai dikerjakan",
        "selesai" => "Sepatu sudah diambil pelanggan",
        _ => ""
    };
}

public sealed class StaffOrderDetailViewModel
{
    public ulong Id { get; set; }
    public string OrderCode { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string CustomerPhone { get; set; } = "";
    public string HandlerName { get; set; } = "";
    public string Status { get; set; } = "";
    public string PaymentStatus { get; set; } = "";
    public string? PaymentMethod { get; set; }
    public decimal Total { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public string? ConfirmedByName { get; set; }
    public IReadOnlyList<StaffOrderDetailItem> Items { get; set; } = Array.Empty<StaffOrderDetailItem>();
    public IReadOnlyList<StaffOrderHistoryEntry> History { get; set; } = Array.Empty<StaffOrderHistoryEntry>();

    public bool IsPaid => PaymentStatus == "lunas";
    public bool IsActive => StaffOrderWorkflow.IsActive(Status);
    public bool CanConfirmPayment => IsActive && PaymentStatus == "belum_bayar";
    public string? NextStatus => StaffOrderWorkflow.NextStatus(Status);
    public string StatusLabel => StaffOrderWorkflow.Label(Status);
    public string StatusClass => StaffOrderWorkflow.Badge(Status);
    public string PaymentLabel => PaymentStatus switch
    {
        "lunas" => "Lunas",
        "belum_bayar" => "Belum Bayar",
        "expired" => "Kedaluwarsa",
        _ => "Belum diketahui"
    };
    public string PaymentClass => IsPaid ? "k2-badge-green" : "k2-badge-red";
    public string MethodLabel => !IsPaid ? "—" : PaymentMethod switch
    {
        "tunai" => "Tunai",
        "qris_toko" => "QRIS Toko",
        _ => "Belum tercatat"
    };
}

public sealed class StaffOrderDetailItem
{
    public string ServiceName { get; set; } = "";
    public int Quantity { get; set; }
    public string? ShoeDescription { get; set; }
    public decimal Subtotal { get; set; }
}

public sealed class StaffOrderHistoryEntry
{
    public string Status { get; set; } = "";
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; }
    public string ActorName { get; set; } = "";
    public string? ActorRole { get; set; }
    public string ActorRoleLabel => ActorRole switch
    {
        "admin" => "Admin (Owner)",
        "kasir" => "Kasir",
        _ => ""
    };
}

public sealed class StaffOrderMutationRow
{
    public ulong Id { get; set; }
    public string Status { get; set; } = "";
    public string PaymentStatus { get; set; } = "";
    public decimal Total { get; set; }
}

public sealed class StaffOrderPaymentRow
{
    public ulong Id { get; set; }
    public string Status { get; set; } = "";
}
