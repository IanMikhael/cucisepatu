namespace MyKicksBuddy.Models.Payroll;

public sealed class PayrollHistoryRow
{
    public ulong PayrollId { get; set; }
    public ulong EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = "";
    public string FullName { get; set; } = "";
    public string JobTitle { get; set; } = "";
    public int Year { get; set; }
    public int Month { get; set; }
    public DateTime? PaymentDate { get; set; }
    public string? PaymentMethod { get; set; }
    public decimal NetPay { get; set; }
    public decimal TotalPaid { get; set; }
}

public sealed class PayrollHistoryModel
{
    public int Year { get; set; }
    public ulong? EmployeeId { get; set; }
    public IReadOnlyList<PayrollHistoryRow> Rows { get; set; } = Array.Empty<PayrollHistoryRow>();
}
