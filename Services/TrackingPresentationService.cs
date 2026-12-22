using System.Globalization;
using MyKicksBuddy.Models.Tracking;

namespace MyKicksBuddy.Services;

public class TrackingPresentationService
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("id-ID");
    private static readonly (string Key, string Label)[] Steps =
    {
        ("diterima", "Diterima"),
        ("dicuci", "Dicuci"),
        ("siap_diambil", "Siap Diambil"),
        ("selesai", "Selesai")
    };

    public TrackingDetailViewModel CreateDetail(TrackingOrderViewModel order)
    {
        int currentIndex = Array.FindIndex(Steps, step => step.Key == order.Status);
        // Reuse the same estimate rule as the customer home. The service duration
        // is current master data, not a promised or snapshotted delivery time.
        var estimate = CustomerHomePresentation.EstimatedReady(new CustomerHomeOrder
        {
            CreatedAt = order.CreatedAt,
            Items = order.Items.Select(i => new CustomerHomeItem
            {
                EstimatedHours = i.EstimatedHours,
                EstimatedDurationDays = i.EstimatedDurationDays
            }).ToList()
        });
        var estimateLabel = estimate.HasValue ? FormatDay(estimate.Value) : null;
        var (pickupLabel, pickupValue) = Pickup(order, estimateLabel);
        return new TrackingDetailViewModel
        {
            OrderId = order.OrderId,
            OrderCode = order.OrderCode,
            CreatedAtLabel = FormatDate(order.CreatedAt),
            CustomerName = CleanName(order.CustomerName),
            CashierName = CleanName(order.CashierName),
            StatusLabel = currentIndex >= 0 ? Steps[currentIndex].Label :
                order.Status == "dibatalkan" ? "Dibatalkan" : "Status belum dikenali",
            StatusBadgeClass = order.Status switch
            {
                "selesai" => "badge-success",
                "diterima" or "dicuci" or "siap_diambil" => "badge-primary",
                _ => "badge-warning"
            },
            PaymentLabel = GetPaymentLabel(order),
            PaymentBadgeClass = order.PaymentStatus == "lunas" ? "badge-success" : "badge-warning",
            PaymentMethodLabel = order.PaymentMethod switch
            {
                "tunai" => "Tunai",
                "qris_toko" => "QRIS Toko",
                _ => "Belum tercatat"
            },
            PickupLabel = pickupLabel,
            PickupValue = pickupValue,
            EstimatedReadyLabel = estimateLabel,
            IsCompleted = order.Status == "selesai",
            IsReady = order.Status == "siap_diambil",
            IsCancelled = order.Status == "dibatalkan",
            IsPaid = order.PaymentStatus == "lunas",
            IsPaymentOverdue = order.PaymentStatus == "expired" ||
                (order.PaymentStatus == "belum_bayar" && order.PaymentDeadlinePassed),
            TotalLabel = FormatMoney(order.Total),
            PaymentDeadlineLabel = GetPaymentDeadline(order),
            Timeline = BuildTimeline(order, currentIndex, estimateLabel),
            Items = BuildItems(order)
        };
    }

    private static string? CleanName(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string GetPaymentLabel(TrackingOrderViewModel order) =>
        order.PaymentStatus switch
        {
            "lunas" => "Lunas",
            "expired" => "Melewati batas bayar",
            "belum_bayar" when order.PaymentDeadlinePassed => "Melewati batas bayar",
            "belum_bayar" => "Belum Bayar",
            _ => "Status pembayaran belum dikenali"
        };

    private static string? GetPaymentDeadline(TrackingOrderViewModel order) =>
        order.PaymentStatus == "belum_bayar" && !order.PaymentDeadlinePassed &&
        order.PaymentExpiresAt.HasValue ? FormatDate(order.PaymentExpiresAt.Value) : null;

    private static DateTime? RecordedAt(TrackingOrderViewModel order, string status) =>
        order.StatusHistory.Where(h => h.Status == status).OrderBy(h => h.CreatedAt)
            .Select(h => (DateTime?)h.CreatedAt).LastOrDefault();

    private static (string Label, string Value) Pickup(TrackingOrderViewModel order, string? estimate)
    {
        if (order.Status == "selesai")
        {
            var pickedUp = RecordedAt(order, "selesai");
            return ("Selesai / diambil", pickedUp.HasValue ? FormatDate(pickedUp.Value) : "Waktu belum tercatat");
        }
        if (order.Status == "siap_diambil")
        {
            var ready = RecordedAt(order, "siap_diambil");
            return ("Siap diambil sejak", ready.HasValue ? FormatDate(ready.Value) : "Waktu belum tercatat");
        }
        if (order.Status is "diterima" or "dicuci")
            return ("Estimasi siap diambil", estimate ?? "Belum tersedia");
        return ("Pengambilan", "Tidak tersedia");
    }

    private static IReadOnlyList<TrackingTimelineStepViewModel> BuildTimeline(
        TrackingOrderViewModel order, int currentIndex, string? estimate)
    {
        return Steps.Select((step, index) =>
        {
            // Current persisted status controls progress. A future-stage log must
            // not reveal a future date or mark a stage completed ahead of status.
            // For cancelled/unknown status only actual recorded stages are shown.
            var recorded = (currentIndex < 0 || index <= currentIndex)
                ? RecordedAt(order, step.Key) : null;
            bool completed = currentIndex == 3 || (currentIndex >= 0 && index < currentIndex)
                || (currentIndex < 0 && recorded.HasValue);
            bool isCurrent = currentIndex == index;
            // For completed orders all four stages use completed circles; the last
            // still retains aria-current for assistive technology.
            var state = completed ? "complete" : isCurrent ? "current" : "pending";
            string timestamp;
            if (recorded.HasValue)
                timestamp = FormatDate(recorded.Value);
            else if (completed || isCurrent)
                timestamp = "Waktu belum tercatat";
            else if (currentIndex >= 0 && step.Key == "siap_diambil" && estimate is not null)
                timestamp = "Belum · perkiraan " + estimate;
            else
                timestamp = "Belum";

            return new TrackingTimelineStepViewModel
            {
                Label = step.Label,
                StateCssClass = state,
                IsCurrent = isCurrent,
                TimestampText = timestamp,
                Marker = state == "complete" ? "✓" : ""
            };
        }).ToList();
    }

    private static IReadOnlyList<TrackingItemDisplayModel> BuildItems(TrackingOrderViewModel order) =>
        order.Items.Select(item => new TrackingItemDisplayModel
        {
            ServiceName = item.ServiceName,
            Description = string.IsNullOrWhiteSpace(item.ShoeDescription) || item.ShoeDescription.Trim() == "-"
                ? null : item.ShoeDescription,
            Quantity = item.Qty,
            QuantityAndPrice = $"{item.Qty} × {FormatMoney(item.Price)}",
            SubtotalLabel = FormatMoney(item.Subtotal)
        }).ToList();

    private static string FormatDay(DateTime date) => date.ToString("d MMM yyyy", Culture);
    private static string FormatDate(DateTime date) => date.ToString("d MMM yyyy, HH.mm", Culture);
    private static string FormatMoney(decimal amount) =>
        "Rp " + amount.ToString(amount == decimal.Truncate(amount) ? "N0" : "N2", Culture);
}
