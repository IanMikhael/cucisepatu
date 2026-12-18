using System.Globalization;
using MyKicksBuddy.Models.Tracking;

namespace MyKicksBuddy.Services;

public class TrackingPresentationService
{
    private static readonly CultureInfo Culture =
        CultureInfo.GetCultureInfo("id-ID");

    private static readonly (string Key, string Label)[] Steps =
    {
        ("diterima", "Pesanan Diterima"),
        ("dicuci", "Sedang Dicuci"),
        ("siap_diambil", "Siap Diambil"),
        ("selesai", "Selesai")
    };

    public TrackingDetailViewModel CreateDetail(
        TrackingOrderViewModel order)
    {
        int currentIndex = Array.FindIndex(
            Steps,
            step => step.Key == order.Status
        );

        return new TrackingDetailViewModel
        {
            OrderCode = order.OrderCode,

            CreatedAtLabel = FormatDate(order.CreatedAt),

            StatusLabel = GetStatusLabel(order.Status, currentIndex),

            StatusBadgeClass = GetStatusBadge(order.Status),

            PaymentLabel = GetPaymentLabel(order),

            PaymentBadgeClass = order.PaymentStatus == "lunas"
                ? "badge-success"
                : "badge-warning",

            TotalLabel = FormatMoney(order.Total),

            PaymentDeadlineLabel = GetPaymentDeadline(order),

            IsCancelled = order.Status == "dibatalkan",

            Timeline = BuildTimeline(order, currentIndex),

            Items = BuildItems(order)
        };
    }

    private static string GetStatusLabel(
        string status,
        int currentIndex)
    {
        if (currentIndex >= 0)
            return Steps[currentIndex].Label;

        return status == "dibatalkan"
            ? "Dibatalkan"
            : "Status Belum Dikenali";
    }

    private static string GetStatusBadge(string status)
    {
        return status switch
        {
            "selesai" => "badge-success",
            "dibatalkan" => "badge-warning",
            "diterima" or "dicuci" or "siap_diambil" => "badge-primary",
            _ => "badge-warning"
        };
    }

    private static string GetPaymentLabel(
        TrackingOrderViewModel order)
    {
        return order.PaymentStatus switch
        {
            "lunas" => "Lunas",
            "expired" => "Kedaluwarsa",

            "belum_bayar" when order.PaymentDeadlinePassed
                => "Batas Pembayaran Terlewati",

            "belum_bayar" => "Belum Bayar",

            _ => "Status Pembayaran Belum Dikenali"
        };
    }

    private static string? GetPaymentDeadline(
        TrackingOrderViewModel order)
    {
        if (order.PaymentStatus != "belum_bayar" ||
            order.PaymentDeadlinePassed ||
            !order.PaymentExpiresAt.HasValue)
        {
            return null;
        }

        return FormatDate(order.PaymentExpiresAt.Value);
    }

    private static IReadOnlyList<TrackingTimelineStepViewModel>
        BuildTimeline(
            TrackingOrderViewModel order,
            int currentIndex)
    {
        return Steps.Select((step, index) =>
        {
            var record = order.StatusHistory
                .Where(history => history.Status == step.Key)
                .OrderBy(history => history.CreatedAt)
                .FirstOrDefault();

            bool isCurrent = index == currentIndex;
            bool recorded = record != null;

            string state = isCurrent
                ? "current"
                : recorded
                    ? "complete"
                    : "pending";

            string timestamp = record != null
                ? FormatDate(record.CreatedAt)
                : index <= currentIndex
                    ? "Waktu belum tercatat."
                    : "Belum tercatat.";

            return new TrackingTimelineStepViewModel
            {
                Label = step.Label,
                StateCssClass = state,
                IsCurrent = isCurrent,
                TimestampText = timestamp,

                Marker = recorded && !isCurrent
                    ? "\u2713"
                    : (index + 1).ToString()
            };
        }).ToList();
    }

    private static IReadOnlyList<TrackingItemDisplayModel>
        BuildItems(TrackingOrderViewModel order)
    {
        return order.Items.Select(item =>
            new TrackingItemDisplayModel
            {
                ServiceName = item.ServiceName,

                Description =
                    string.IsNullOrWhiteSpace(item.ShoeDescription) ||
                    item.ShoeDescription == "-"
                        ? null
                        : item.ShoeDescription,

                QuantityAndPrice =
                    $"{item.Qty} x {FormatMoney(item.Price)}",

                SubtotalLabel = FormatMoney(item.Subtotal)
            }
        ).ToList();
    }

    private static string FormatDate(DateTime date)
    {
        return date.ToString("dd MMMM yyyy, HH.mm", Culture);
    }

    private static string FormatMoney(decimal amount)
    {
        string format = amount == decimal.Truncate(amount)
            ? "N0"
            : "N2";

        return "Rp " + amount.ToString(format, Culture);
    }
}
