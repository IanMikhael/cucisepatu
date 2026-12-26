using System.Globalization;

namespace MyKicksBuddy.Models;

public sealed class ReportOrderRow
{
    public ulong Id { get; set; }
    public string OrderCode { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public ulong? CashierId { get; set; }
    public string CashierName { get; set; } = "";
    public string Method { get; set; } = "";
    public string PaymentStatus { get; set; } = "";
    public decimal Total { get; set; }
    public decimal? GrossAmount { get; set; }
    public string MethodLabel => Method switch
    {
        "tunai" => "Tunai", "qris_toko" => "QRIS Toko", _ => "—"
    };
    public bool IsPaid => PaymentStatus == "lunas";
    public string PaymentLabel => IsPaid ? "Lunas" : "Belum Bayar";
}

public sealed class ReportAggregateRow
{
    public string Name { get; set; } = "";
    public long Transactions { get; set; }
    public decimal Revenue { get; set; }
}

public sealed class ReportTableModel
{
    public string FirstColumn { get; init; } = "Nama";
    public IReadOnlyList<ReportAggregateRow> Rows { get; init; } = Array.Empty<ReportAggregateRow>();
    public long TotalTransactions => Rows.Sum(x => x.Transactions);
    public decimal TotalRevenue => Rows.Sum(x => x.Revenue);
}

public sealed class TransactionReportModel
{
    public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("id-ID");
    public DateTime Start { get; init; }
    public DateTime End { get; init; }
    public string Period { get; init; } = "weekly";
    public DateTime GeneratedAt { get; init; }
    public string OwnerName { get; init; } = "";
    public IReadOnlyList<ReportOrderRow> Orders { get; init; } = Array.Empty<ReportOrderRow>();
    public ReportTableModel Services { get; init; } = new();
    public ReportTableModel Methods { get; init; } = new();
    public ReportTableModel Cashiers { get; init; } = new();
    public long MissingPaymentDates { get; init; }
    public long PaidCount => Orders.LongCount(x => x.IsPaid);
    public decimal Revenue => Orders.Where(x => x.IsPaid).Sum(x => x.Total);
    public long UnpaidCount => Orders.LongCount(x => !x.IsPaid);
    public decimal UnpaidAmount => Orders.Where(x => !x.IsPaid).Sum(x => x.Total);
    public decimal Average => PaidCount == 0 ? 0 : Revenue / PaidCount;
    public long AmountMismatches => Orders.LongCount(x => x.IsPaid && x.GrossAmount != x.Total);
    public bool ServiceTotalMismatch => Services.TotalRevenue != Revenue;
    public string RangeLabel => Start == End ? Start.ToString("d MMMM yyyy", Culture)
        : Start.Month == End.Month && Start.Year == End.Year
            ? $"{Start.Day} – {End.ToString("d MMMM yyyy", Culture)}"
            : $"{Start.ToString("d MMM yyyy", Culture)} – {End.ToString("d MMM yyyy", Culture)}";
    public static string Rp(decimal value) => "Rp " + value.ToString("N0", Culture);
    public const string BasisNote = "Pendapatan dan transaksi lunas berdasarkan tanggal pelunasan. Belum lunas: pesanan yang dibuat dalam periode ini dan masih belum dibayar saat laporan dibuat.";
    public const string ServiceNote = "Satu transaksi dapat mencakup beberapa layanan. Jumlah transaksi pada rekap layanan dapat melebihi jumlah transaksi unik.";
    public static readonly string[] AllowedSections = { "summary", "services", "methods", "cashiers", "orders" };
}
