using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;

namespace MyKicksBuddy.Models.Payroll;

public sealed class FixedPayrollPaymentRecord
{
    public ulong Id { get; set; }
    public ulong CashierId { get; set; }
    public string FullName { get; set; } = "";
    public int Year { get; set; }
    public int Month { get; set; }
    public long SalaryAmount { get; set; }
    public string Status { get; set; } = "";
    public string? PaymentMethod { get; set; }
    public DateTime? PaymentDate { get; set; }
    public string? PaymentDestinationMasked { get; set; }
    public string? PaymentProofPath { get; set; }
    public ulong? PaidBy { get; set; }
    public string? PaidByName { get; set; }
    public DateTime? PaidAt { get; set; }
    public bool IsSimulation { get; set; }
    public bool IsPaid => Status == "paid";
}

public sealed class FixedPayrollPaymentInput
{
    public ulong Id { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public long ExpectedSalary { get; set; }
    public string? Filter { get; set; }
    [Required]
    [RegularExpression("^(tunai|transfer_bank)$")]
    public string? Method { get; set; }
    [Required]
    [DataType(DataType.Date)]
    public DateTime? PaymentDate { get; set; }
    [StringLength(60)]
    public string? BankName { get; set; }
    [StringLength(4)]
    public string? LastFour { get; set; }
    public IFormFile? Proof { get; set; }
    public bool Confirm { get; set; }
    public bool Simulate { get; set; }
}

public sealed class FixedPayrollPaymentViewModel
{
    public FixedPayrollPaymentRecord Record { get; set; } = new();
    public string Filter { get; set; } = "all";
    public bool Development { get; set; }
}

public static class FixedPayrollPaymentRules
{
    public static (DateTime Date, string? Destination) Validate(
        FixedPayrollPaymentRecord record, FixedPayrollPaymentInput input,
        DateTime today, bool development)
    {
        if (record.Id != input.Id || record.Year != input.Year || record.Month != input.Month ||
            record.SalaryAmount != input.ExpectedSalary || record.SalaryAmount < 1 ||
            record.SalaryAmount > 9_999_999_999L)
            throw new FixedPayrollRuleException("Data penggajian berubah atau tidak sesuai. Buka kembali modal pembayaran.");
        if (record.Status != "unpaid")
            throw new FixedPayrollRuleException("Gaji ini sudah dibayar atau statusnya tidak valid.");
        if (!input.Confirm)
            throw new FixedPayrollRuleException("Konfirmasi pencatatan pembayaran wajib dicentang.");
        if (development && !input.Simulate)
            throw new FixedPayrollRuleException("Konfirmasi simulasi Development wajib dicentang.");
        if (!development && input.Simulate)
            throw new FixedPayrollRuleException("Simulasi hanya diperbolehkan pada lingkungan Development.");

        if (record.Year < 2000 || record.Year > today.Year || record.Month < 1 || record.Month > 12 ||
            (record.Year == today.Year && record.Month > today.Month))
            throw new FixedPayrollRuleException("Periode penggajian tidak valid.");
        var current = record.Year == today.Year && record.Month == today.Month;
        if (current && !development)
            throw new FixedPayrollRuleException("Pencatatan gaji periode berjalan hanya tersedia sebagai simulasi Development.");
        var minimum = current
            ? new DateTime(record.Year, record.Month, 1)
            : new DateTime(record.Year, record.Month, DateTime.DaysInMonth(record.Year, record.Month));
        if (input.PaymentDate is null || input.PaymentDate.Value.Date < minimum ||
            input.PaymentDate.Value.Date > today.Date)
            throw new FixedPayrollRuleException("Tanggal bayar berada di luar periode yang diizinkan atau di masa depan.");

        if (input.Method == "tunai")
            return (input.PaymentDate.Value.Date, null);
        if (input.Method != "transfer_bank")
            throw new FixedPayrollRuleException("Metode pembayaran tidak valid.");
        var bank = (input.BankName ?? "").Trim();
        var lastFour = (input.LastFour ?? "").Trim();
        if (!Regex.IsMatch(bank, @"\A[A-Za-z .&()'-]{2,60}\z") ||
            !bank.Any(char.IsLetter) || !Regex.IsMatch(lastFour, @"\A[0-9]{4}\z"))
            throw new FixedPayrollRuleException("Isi nama bank dan empat digit terakhir rekening tujuan.");
        return (input.PaymentDate.Value.Date, bank + " · ****" + lastFour);
    }
}
