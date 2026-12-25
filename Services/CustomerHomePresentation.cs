using System.Globalization;
using MyKicksBuddy.Models.Tracking;

namespace MyKicksBuddy.Services;

public static class CustomerHomePresentation
{
    private static readonly CultureInfo Id = CultureInfo.GetCultureInfo("id-ID");
    private static readonly string[] Statuses = { "diterima", "dicuci", "siap_diambil", "selesai" };
    private static readonly string[] Labels = { "Diterima", "Dicuci", "Siap Diambil", "Selesai" };

    // Receipt + phone is only a limited proof of ownership. Broad access remains local QA.
    public static bool FullPortalEnabled(string environmentName) =>
        string.Equals(environmentName, "Development", StringComparison.OrdinalIgnoreCase);

    public static string StatusLabel(string status)
    {
        var index = Array.IndexOf(Statuses, status);
        return index < 0 ? "Status belum diketahui" : Labels[index];
    }

    public static string PaymentLabel(CustomerHomeOrder order) =>
        order.PaymentStatus == "lunas" ? "Lunas" :
        order.PaymentStatus == "expired" ? "Melewati batas bayar" :
        order.PaymentStatus == "belum_bayar" ? "Belum Bayar" : "Belum diketahui";

    public static string PaymentMethod(CustomerHomeOrder order) => order.PaymentMethod switch
    {
        "tunai" => "Tunai",
        "qris_toko" => "QRIS Toko",
        _ => ""
    };

    public static string Services(CustomerHomeOrder order) =>
        order.Items.Count == 0 ? "Rincian layanan belum tercatat" :
        string.Join(" · ", order.Items.Select(i => $"{i.ServiceName} × {i.Qty}"));

    public static string Shoes(CustomerHomeOrder order) => string.Join(" · ",
        order.Items.Select(i => i.ShoeDescription).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct());

    public static DateTime? EstimatedReady(CustomerHomeOrder order)
    {
        if (order.Items.Count == 0) return null;
        var hours = order.Items.Select(i => i.EstimatedHours is > 0
            ? (long)i.EstimatedHours.Value
            : i.EstimatedDurationDays is > 0 ? (long)i.EstimatedDurationDays.Value * 24 : 0).ToArray();
        // Do not pretend we know the estimate if one of the services has no duration.
        if (hours.Any(h => h <= 0)) return null;
        try { return order.CreatedAt.AddHours(hours.Max()); }
        catch (ArgumentOutOfRangeException) { return null; }
    }

    public static IReadOnlyList<CustomerHomeStep> Timeline(CustomerHomeOrder order)
    {
        var current = Array.IndexOf(Statuses, order.Status);
        return Statuses.Select((status, i) => new CustomerHomeStep(
            Labels[i], i < current ? "done" : i == current ? "current" : "pending",
            i <= current ? order.Logs.Where(l => l.Status == status)
                .Select(l => (DateTime?)l.CreatedAt).LastOrDefault() : null)).ToArray();
    }

    public static string Date(DateTime date) => date.ToString("d MMM yyyy", Id);
    public static string Timestamp(DateTime date) => date.ToString("d MMM · HH.mm", Id);
    public static string Money(decimal amount) => "Rp " + amount.ToString("N0", Id);
}
