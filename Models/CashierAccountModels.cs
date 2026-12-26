namespace MyKicksBuddy.Models;

public sealed class CashierAccountRow
{
    public ulong Id { get; set; }
    public string FullName { get; set; } = "";
    public string? Email { get; set; }
    public string Phone { get; set; } = "";
    public bool IsActive { get; set; }
    public long Transactions { get; set; }
    public long? MonthlySalary { get; set; }
}

public sealed class CashierAccountList
{
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
    public IReadOnlyList<CashierAccountRow> Accounts { get; set; } = Array.Empty<CashierAccountRow>();
}

public sealed class CashierAccountForm
{
    public const long MaximumMonthlySalary = 9_999_999_999L;
    public ulong Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public long? MonthlySalary { get; set; }
    public string? Password { get; set; }
}

public sealed class CashierResetForm
{
    public ulong Id { get; set; }
    public string? Password { get; set; }
    public string? ConfirmPassword { get; set; }
}
