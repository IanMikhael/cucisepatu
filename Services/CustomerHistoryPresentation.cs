using System.Globalization;
using MyKicksBuddy.Models.Tracking;

namespace MyKicksBuddy.Services;

public static class CustomerHistoryPresentation
{
    public const int PageSize = 20;
    private static readonly CultureInfo Id = CultureInfo.GetCultureInfo("id-ID");

    public static CustomerHistoryFilter ParseFilter(string? value) =>
        value?.Trim().ToLowerInvariant() switch
        {
            "berjalan" => CustomerHistoryFilter.Active,
            "selesai" => CustomerHistoryFilter.Completed,
            _ => CustomerHistoryFilter.All
        };

    public static string FilterKey(CustomerHistoryFilter filter) => filter switch
    {
        CustomerHistoryFilter.Active => "berjalan",
        CustomerHistoryFilter.Completed => "selesai",
        _ => "semua"
    };

    public static int PageCount(long totalCount) => totalCount <= 0 ? 1 :
        (int)Math.Min((totalCount - 1) / PageSize + 1, int.MaxValue);

    public static int NormalizePage(int requestedPage, long totalCount) =>
        Math.Clamp(requestedPage, 1, PageCount(totalCount));

    public static long Offset(int page) => (Math.Max(page, 1) - 1L) * PageSize;

    public static string StatusLabel(string status) => status == "dibatalkan"
        ? "Dibatalkan" : CustomerHomePresentation.StatusLabel(status);

    public static string StatusBadge(string status) => status switch
    {
        "selesai" => "cp-green",
        "diterima" or "dicuci" or "siap_diambil" => "",
        _ => "cp-amber"
    };

    public static string PaymentLabel(CustomerHomeOrder order) =>
        order.PaymentStatus == "expired" ? "Melewati batas bayar" :
        CustomerHomePresentation.PaymentLabel(order);

    public static string Money(decimal amount) =>
        "Rp " + amount.ToString(amount == decimal.Truncate(amount) ? "N0" : "N2", Id);

    public static string EmptyMessage(CustomerHistoryFilter filter) => filter switch
    {
        CustomerHistoryFilter.Active => "Belum ada pesanan berjalan.",
        CustomerHistoryFilter.Completed => "Belum ada pesanan selesai.",
        _ => "Belum ada pesanan."
    };
}
