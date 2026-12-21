using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace MyKicksBuddy.Models.Payroll;

public class PayrollOperationInput
{
    public ulong PayrollId { get; set; }
    public ulong EmployeeId { get; set; }
    [Range(2000, 9999)] public int Year { get; set; }
    [Range(1, 12)] public int Month { get; set; }
    public bool Confirm { get; set; }
    public bool SimulateCurrentPeriod { get; set; }
}

public sealed class PayrollPaymentInput : PayrollOperationInput
{
    [Required] [RegularExpression("^(tunai|transfer_bank)$")]
    public string Method { get; set; } = "";
    [Required] [DataType(DataType.Date)]
    public DateTime? PaymentDate { get; set; }
    [StringLength(60)]
    [RegularExpression(@"^[A-Za-z .&()'-]{2,60}$", ErrorMessage = "Masukkan nama bank, bukan nomor rekening.")]
    public string? BankName { get; set; }
    [RegularExpression("^[0-9]{4}$", ErrorMessage = "Masukkan tepat empat digit terakhir rekening.")]
    public string? LastFour { get; set; }
    public IFormFile? Proof { get; set; }
}

public sealed class PayrollProofInfo
{
    public ulong PayrollId { get; set; }
    public string? StorageKey { get; set; }
}

public static class PayrollPaymentPolicy
{
    public static void EnsureAllowedPeriod(int year, int month, DateTime today, bool development, bool simulate)
    {
        if (year < 2000 || year > today.Year || month < 1 || month > 12 ||
            (year == today.Year && month > today.Month))
            throw new PayrollRuleException("Periode payroll tidak valid.");
        var current = today.Year == year && today.Month == month;
        if (current && (!development || !simulate))
            throw new PayrollRuleException("Periode masih berjalan. Penyelesaian hanya diizinkan untuk simulasi yang dikonfirmasi pada lingkungan Development.");
    }
    public static string? MaskDestination(PayrollPaymentInput form)
    {
        if (form.Method == "tunai") return null;
        if (form.Method != "transfer_bank") throw new PayrollRuleException("Metode pembayaran tidak valid.");
        var bank = (form.BankName ?? "").Trim();
        var last = (form.LastFour ?? "").Trim();
        if (!System.Text.RegularExpressions.Regex.IsMatch(bank, @"^[A-Za-z .&()'-]{2,60}$") ||
            !bank.Any(char.IsLetter) || !System.Text.RegularExpressions.Regex.IsMatch(last, "^[0-9]{4}$"))
            throw new PayrollRuleException("Masukkan nama bank dan tepat empat digit terakhir rekening; jangan masukkan nomor rekening lengkap.");
        return bank + " · ****" + last;
    }
    public static DateTime ValidatePaymentDate(PayrollPaymentInput form, DateTime today, bool development)
    {
        EnsureAllowedPeriod(form.Year, form.Month, today, development, form.SimulateCurrentPeriod);
        if (form.PaymentDate is null) throw new PayrollRuleException("Tanggal pembayaran wajib diisi.");
        var first = new DateTime(form.Year, form.Month, 1);
        var last = new DateTime(form.Year, form.Month, DateTime.DaysInMonth(form.Year, form.Month));
        var isCurrentSimulation = development && form.SimulateCurrentPeriod &&
            form.Year == today.Year && form.Month == today.Month;
        var earliest = isCurrentSimulation ? first : last;
        var day = form.PaymentDate.Value.Date;
        if (day < earliest || day > today.Date)
            throw new PayrollRuleException("Tanggal pembayaran berada di luar periode yang diizinkan atau masih di masa depan.");
        return day;
    }
}
