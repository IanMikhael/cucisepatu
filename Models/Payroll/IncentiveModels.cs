using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace MyKicksBuddy.Models.Payroll;

public static class IncentiveTime
{
    public static DateTime Now => DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime;
    public static DateTime? Local(long? epoch) => epoch.HasValue
        ? DateTimeOffset.FromUnixTimeSeconds(epoch.Value).ToOffset(TimeSpan.FromHours(7)).DateTime : null;
    public static string Rupiah(decimal amount) => "Rp " + amount.ToString(
        decimal.Truncate(amount) == amount ? "N0" : "N2", CultureInfo.GetCultureInfo("id-ID"));
}

public sealed class IncentiveServiceRow
{
    public ulong ServiceId { get; set; }
    public string ServiceName { get; set; } = "";
    public bool IsActive { get; set; }
    public decimal? Amount { get; set; }
    public DateTime? EffectiveFrom { get; set; }
}
public sealed class IncentiveRateRow
{
    public ulong Id { get; set; }
    public ulong ServiceId { get; set; }
    public string ServiceName { get; set; } = "";
    public decimal Amount { get; set; }
    public DateTime EffectiveFrom { get; set; }
}
public sealed class IncentiveRateForm
{
    public ulong ServiceId { get; set; }
    [Display(Name = "Insentif per unit layanan (Rp)")]
    [Required(ErrorMessage = "Nominal wajib diisi, termasuk 0.")]
    [Range(typeof(long), "0", "9999999999", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "Nominal harus antara 0 dan 9999999999 rupiah bulat.")]
    public long? Amount { get; set; }
    [Display(Name = "Berlaku sejak")]
    [Required(ErrorMessage = "Tanggal berlaku wajib diisi.")]
    [DataType(DataType.Date)]
    public DateTime? EffectiveFrom { get; set; }
}
public sealed class IncentiveIndexModel
{
    public IReadOnlyList<IncentiveServiceRow> Services { get; set; } = Array.Empty<IncentiveServiceRow>();
    public IReadOnlyList<IncentiveRateRow> History { get; set; } = Array.Empty<IncentiveRateRow>();
}
public sealed class WorkRow
{
    public ulong ItemId { get; set; }
    public ulong OrderId { get; set; }
    public ulong ServiceId { get; set; }
    public string OrderCode { get; set; } = "";
    public string ShoeDescription { get; set; } = "";
    public string ServiceName { get; set; } = "";
    public int Qty { get; set; }
    public string OrderStatus { get; set; } = "";
    public long? OrderedEpoch { get; set; }
    public long? ReadyEpoch { get; set; }
    public long? FinishedEpoch { get; set; }
    public ulong? AssignmentId { get; set; }
    public ulong? EmployeeId { get; set; }
    public string? EmployeeName { get; set; }
    public string? EmployeeCode { get; set; }
    public string? AssignmentStatus { get; set; }
    public decimal? UnitIncentive { get; set; }
    public int? CreditedQty { get; set; }
    public DateTime? CompletedAt { get; set; }
    public ulong? PayrollId { get; set; }
    public string? Notes { get; set; }
    public DateTime? OrderedAt => IncentiveTime.Local(OrderedEpoch);
    public DateTime? Completion => OrderStatus switch
    {
        "siap_diambil" => IncentiveTime.Local(ReadyEpoch),
        "selesai" => IncentiveTime.Local(ReadyEpoch ?? FinishedEpoch),
        _ => null
    };
    public bool IsEligible => Completion.HasValue && OrderedAt.HasValue &&
        Completion.Value >= OrderedAt.Value && Completion.Value <= IncentiveTime.Now;
    public bool HasWorkOrder => OrderStatus is "diterima" or "dicuci" or "siap_diambil" or "selesai";
    public decimal? Credit => UnitIncentive.HasValue && CreditedQty.HasValue
        ? UnitIncentive.Value * CreditedQty.Value : null;
    public string StatusLabel => PayrollId.HasValue ? "Masuk payroll" : AssignmentStatus switch
    {
        "assigned" => "Ditugaskan", "validated" => "Tervalidasi", "void" => "Dibatalkan",
        _ => "Belum ditugaskan"
    };
}
public sealed class WorkEmployee
{
    public ulong EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public bool IsActive { get; set; }
    public DateTime? HireDate { get; set; }
}
public sealed class WorkIndexModel
{
    public string Search { get; set; } = "";
    public string Filter { get; set; } = "all";
    public IReadOnlyList<WorkRow> Rows { get; set; } = Array.Empty<WorkRow>();
    public bool HasMore { get; set; }
}
public sealed class WorkDetailModel
{
    public WorkRow Work { get; set; } = new();
    public IReadOnlyList<WorkEmployee> Employees { get; set; } = Array.Empty<WorkEmployee>();
    public IncentiveRateRow? Rate { get; set; }
}
public sealed class WorkRuleException : Exception
{
    public WorkRuleException(string message) : base(message) { }
}
