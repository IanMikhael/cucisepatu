using System.Globalization;

namespace MyKicksBuddy.Models.Payroll;

// The fixed-payroll workflow does not use attendance or incentive models.
public static class FixedPayrollPeriod
{
    public static DateTime Today => DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Date;
    public static bool IsValid(int year, int month)
    {
        var today = Today;
        return year >= 2000 && year <= today.Year && month >= 1 && month <= 12
            && (year < today.Year || month <= today.Month);
    }
    public static bool IsHistorical(int year, int month)
    {
        var today = Today;
        return year < today.Year || (year == today.Year && month < today.Month);
    }
    public static DateTime EndExclusive(int year, int month) => new DateTime(year, month, 1).AddMonths(1);
    public static string Label(int year, int month) => new DateTime(year, month, 1)
        .ToString("MMMM yyyy", CultureInfo.GetCultureInfo("id-ID"));
    public static string Rupiah(decimal amount) => "Rp " + amount.ToString("N0", CultureInfo.GetCultureInfo("id-ID"));
}

public sealed class FixedPayrollRow
{
    public ulong CashierId { get; set; }
    public string FullName { get; set; } = "";
    public bool IsActive { get; set; }
    public long? CurrentSalary { get; set; }
    public ulong? PayrollId { get; set; }
    public long? SalaryAmount { get; set; }
    public string? StoredStatus { get; set; }
    public string? PaymentMethod { get; set; }
    public DateTime? PaymentDate { get; set; }
    public bool IsSimulation { get; set; }
    public long LegacyCount { get; set; }
    public ulong? LegacyPaidId { get; set; }

    public bool IsPaid => PayrollId.HasValue && StoredStatus == "paid";
    public bool IsUnpaid => PayrollId.HasValue && StoredStatus == "unpaid";
    public bool IsLegacy => !PayrollId.HasValue && LegacyCount > 0;
    public bool IsMissing => !PayrollId.HasValue && !IsLegacy && !CurrentSalary.HasValue;
    public bool IsReady => !PayrollId.HasValue && !IsLegacy && CurrentSalary.HasValue;
    public long? DisplayAmount => PayrollId.HasValue ? SalaryAmount : IsLegacy ? null : CurrentSalary;
}

public sealed class FixedPayrollIndexModel
{
    public int Year { get; set; }
    public int Month { get; set; }
    public string Filter { get; set; } = "all";
    public FixedPayrollPaymentViewModel? Payment { get; set; }
    public IReadOnlyList<FixedPayrollRow> Rows { get; set; } = Array.Empty<FixedPayrollRow>();
    public IEnumerable<FixedPayrollRow> Visible => Filter switch
    {
        "unpaid" => Rows.Where(r => r.IsUnpaid),
        "paid" => Rows.Where(r => r.IsPaid),
        _ => Rows
    };
    // Only committed period snapshots are included in recorded totals.
    public decimal Total => Rows.Where(r => r.PayrollId.HasValue).Sum(r => (decimal)(r.SalaryAmount ?? 0));
    public decimal PaidAmount => Rows.Where(r => r.IsPaid).Sum(r => (decimal)(r.SalaryAmount ?? 0));
    public decimal UnpaidAmount => Rows.Where(r => r.IsUnpaid).Sum(r => (decimal)(r.SalaryAmount ?? 0));
    public int PaidCount => Rows.Count(r => r.IsPaid);
    public int UnpaidCount => Rows.Count(r => r.IsUnpaid);
    public int MissingCount => Rows.Count(r => r.IsMissing);
    public int ReadyCount => Rows.Count(r => r.IsReady);
    public int LegacyCount => Rows.Count(r => r.IsLegacy);
    public int ActiveCount => Rows.Count(r => r.IsActive);
    public decimal ReadyAmount => Rows.Where(r => r.IsReady).Sum(r => (decimal)(r.CurrentSalary ?? 0));
}

public sealed class FixedPayrollRuleException : Exception
{
    public FixedPayrollRuleException(string message) : base(message) { }
}
