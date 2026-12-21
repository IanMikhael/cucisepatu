using System.ComponentModel.DataAnnotations;

namespace MyKicksBuddy.Models.Payroll;

public sealed class PayrollCandidate
{
    public ulong EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = "";
    public string FullName { get; set; } = "";
    public string JobTitle { get; set; } = "";
    public bool IsActive { get; set; }
    public ulong? AttendanceId { get; set; }
    public ulong? PayrollId { get; set; }
    public string? Status { get; set; }
    public decimal? NetPay { get; set; }
    public int? PresentDays { get; set; }
    public int? ScheduledDays { get; set; }
    public decimal? BaseSalary { get; set; }
    public decimal? MealAllowance { get; set; }
    public decimal? TransportAllowance { get; set; }
    public decimal? Incentive { get; set; }
    public decimal? Bonus { get; set; }
    public decimal? OvertimePay { get; set; }
    public decimal? AbsenceDeduction { get; set; }
    public decimal? OtherDeduction { get; set; }
    public decimal? TotalPaid { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public decimal AdditionalPay => (MealAllowance ?? 0) + (TransportAllowance ?? 0) +
        (Incentive ?? 0) + (Bonus ?? 0) + (OvertimePay ?? 0);
    public decimal TotalDeduction => (AbsenceDeduction ?? 0) + (OtherDeduction ?? 0);
}

public sealed class PayrollIndexModel
{
    public int Year { get; set; }
    public int Month { get; set; }
    public IReadOnlyList<PayrollCandidate> Employees { get; set; } = Array.Empty<PayrollCandidate>();
    public string Filter { get; set; } = "all";
    public IEnumerable<PayrollCandidate> Recorded => Employees.Where(e => e.PayrollId.HasValue);
    public IEnumerable<PayrollCandidate> Paid => Recorded.Where(e => e.Status == "paid");
    public IEnumerable<PayrollCandidate> Unpaid => Recorded.Where(e => e.Status != "paid");
    public IEnumerable<PayrollCandidate> Unprocessed => Employees.Where(e => !e.PayrollId.HasValue);
    public IEnumerable<PayrollCandidate> Visible => Filter switch
    {
        "unpaid" => Unpaid,
        "paid" => Paid,
        "unprocessed" => Unprocessed,
        _ => Employees
    };
    public decimal TotalNet => Recorded.Sum(e => e.NetPay ?? 0);
    public decimal PaidAmount => Paid.Sum(e => e.TotalPaid ?? 0);
    public decimal UnpaidAmount => Unpaid.Sum(e => e.NetPay ?? 0);
    public decimal TotalIncentive => Recorded.Sum(e => e.Incentive ?? 0);
}

public sealed class PayrollSource
{
    public ulong EmployeeId { get; set; }
    public ulong? UserId { get; set; }
    public string EmployeeCode { get; set; } = "";
    public string FullName { get; set; } = "";
    public string JobTitle { get; set; } = "";
    public bool IsActive { get; set; }
    public DateTime? HireDate { get; set; }
    public decimal BaseSalary { get; set; }
    public decimal MealRatePerDay { get; set; }
    public decimal TransportAllowance { get; set; }
    public ulong AttendanceId { get; set; }
    public int ScheduledDays { get; set; }
    public int PresentDays { get; set; }
    public int PaidSickDays { get; set; }
    public int PaidPermissionDays { get; set; }
    public int PaidLeaveDays { get; set; }
    public int UnpaidPermissionDays { get; set; }
    public int UnpaidAbsenceDays { get; set; }
    public int PendingCompletedWork { get; set; }
    public int UnpaidDays => UnpaidPermissionDays + UnpaidAbsenceDays;
    public int Year { get; set; }
    public int Month { get; set; }
    public IReadOnlyList<PayrollCredit> Credits { get; set; } = Array.Empty<PayrollCredit>();
}

public sealed class PayrollCredit
{
    public ulong AssignmentId { get; set; }
    public ulong ItemId { get; set; }
    public ulong ServiceId { get; set; }
    public string ServiceName { get; set; } = "";
    public string OrderStatus { get; set; } = "";
    public int Qty { get; set; }
    public decimal UnitAmount { get; set; }
    public DateTime CompletedAt { get; set; }
}

public sealed class PayrollDraftInput : IValidatableObject
{
    public ulong EmployeeId { get; set; }
    [Range(2000, 9999)] public int Year { get; set; }
    [Range(1, 12)] public int Month { get; set; }
    [Required(ErrorMessage = "Isi bonus, termasuk 0.")]
    [Range(typeof(long), "0", "9999999999", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public long? Bonus { get; set; } = 0;
    [Required(ErrorMessage = "Isi lembur, termasuk 0.")]
    [Range(typeof(long), "0", "9999999999", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public long? Overtime { get; set; } = 0;
    [Required(ErrorMessage = "Isi potongan lain, termasuk 0.")]
    [Range(typeof(long), "0", "9999999999", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public long? OtherDeduction { get; set; } = 0;
    [StringLength(250)] public string? BonusReason { get; set; }
    [StringLength(250)] public string? OvertimeReason { get; set; }
    [StringLength(250)] public string? DeductionReason { get; set; }
    [StringLength(255)] public string? Notes { get; set; }
    [StringLength(64)] public string? PreviewHash { get; set; }
    public bool Confirm { get; set; }
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EmployeeId == 0)
            yield return new ValidationResult("Karyawan tidak valid.");
        if (Bonus > 0 && string.IsNullOrWhiteSpace(BonusReason))
            yield return new ValidationResult("Isi keterangan bonus.", new[] { nameof(BonusReason) });
        if (Overtime > 0 && string.IsNullOrWhiteSpace(OvertimeReason))
            yield return new ValidationResult("Isi dasar perhitungan lembur.", new[] { nameof(OvertimeReason) });
        if (OtherDeduction > 0 && string.IsNullOrWhiteSpace(DeductionReason))
            yield return new ValidationResult("Isi alasan potongan lain.", new[] { nameof(DeductionReason) });
    }
}

public sealed class PayrollLine
{
    public string ComponentCode { get; set; } = "";
    public string ComponentLabel { get; set; } = "";
    public string Direction { get; set; } = "earning";
    public decimal? Quantity { get; set; }
    public decimal? UnitAmount { get; set; }
    public decimal Amount { get; set; }
    public string? Notes { get; set; }
}

public sealed class PayrollCalculation
{
    public decimal BaseSalary { get; set; }
    public decimal MealAllowance { get; set; }
    public decimal TransportAllowance { get; set; }
    public decimal Incentive { get; set; }
    public decimal Bonus { get; set; }
    public decimal OvertimePay { get; set; }
    public decimal AbsenceDeduction { get; set; }
    public decimal OtherDeduction { get; set; }
    public decimal GrossPay { get; set; }
    public decimal NetPay { get; set; }
    public IReadOnlyList<PayrollLine> Lines { get; set; } = Array.Empty<PayrollLine>();
    public string PreviewHash { get; set; } = "";
}

public sealed class PayrollProcessModel
{
    public PayrollSource Source { get; set; } = new();
    public PayrollDraftInput Input { get; set; } = new();
    public PayrollCalculation? Calculation { get; set; }
}

public sealed class PayrollRecord
{
    public ulong Id { get; set; }
    public ulong EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = "";
    public string FullName { get; set; } = "";
    public string JobTitle { get; set; } = "";
    public int Year { get; set; }
    public int Month { get; set; }
    public int ScheduledDays { get; set; }
    public int PresentDays { get; set; }
    public int PaidSickDays { get; set; }
    public int PaidPermissionDays { get; set; }
    public int PaidLeaveDays { get; set; }
    public int UnpaidPermissionDays { get; set; }
    public int UnpaidAbsenceDays { get; set; }
    public decimal BaseSalary { get; set; }
    public decimal MealRatePerDay { get; set; }
    public decimal MealAllowance { get; set; }
    public decimal TransportAllowance { get; set; }
    public decimal Incentive { get; set; }
    public decimal Bonus { get; set; }
    public decimal OvertimePay { get; set; }
    public decimal AbsenceDeduction { get; set; }
    public decimal OtherDeduction { get; set; }
    public decimal GrossPay { get; set; }
    public decimal NetPay { get; set; }
    public decimal TotalPaid { get; set; }
    public string Status { get; set; } = "";
    public string? Notes { get; set; }
    public DateTime? PaymentDate { get; set; }
    public string? PaymentMethod { get; set; }
    public string? PaymentDestinationMasked { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public bool HasPaymentProof { get; set; }
}

public sealed class PayrollDetailModel
{
    public PayrollRecord Payroll { get; set; } = new();
    public IReadOnlyList<PayrollLine> Lines { get; set; } = Array.Empty<PayrollLine>();
    public int CreditedItems { get; set; }
}

public sealed class PayrollRuleException : Exception
{
    public PayrollRuleException(string message) : base(message) { }
}
