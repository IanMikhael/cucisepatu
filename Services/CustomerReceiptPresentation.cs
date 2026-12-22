using System.Globalization;
using System.Text.RegularExpressions;
using MyKicksBuddy.Models.Tracking;

namespace MyKicksBuddy.Services;

public static class CustomerReceiptPresentation
{
    public static CustomerReceiptViewModel Create(TrackingOrderViewModel order)
    {
        // The caller must supply a server-scoped owned order, not form values.
        // Reuse detail presentation to keep all totals, statuses, items and
        // actual/estimated pickup times consistent with tracking.
        return new CustomerReceiptViewModel
        {
            Detail = new TrackingPresentationService().CreateDetail(order),
            CustomerPhone = string.IsNullOrWhiteSpace(order.CustomerPhone)
                ? "Belum tercatat" : order.CustomerPhone.Trim(),
            IsDevelopment = true
        };
    }

    public static string FileName(CustomerReceiptViewModel receipt)
    {
        var code = Regex.Replace(receipt.Detail.OrderCode ?? "", @"[^A-Za-z0-9_-]", "-")
            .Trim('-', '_');
        if (code.Length > 48) code = code[..48];
        if (string.IsNullOrEmpty(code))
            code = receipt.Detail.OrderId.ToString(CultureInfo.InvariantCulture);
        return "resi-" + code + ".pdf";
    }

    public static string PaymentNotice(CustomerReceiptViewModel receipt) =>
        receipt.Detail.IsCancelled
            ? "Pesanan tercatat dibatalkan. Resi ini hanya merupakan catatan pesanan."
            : receipt.Detail.IsPaid
                ? "Status lunas sesuai catatan sistem saat resi dibuat. Bukan bukti transfer bank."
                : "Resi pesanan ini bukan bukti pelunasan. Konfirmasi pembayaran kepada kasir.";
}
