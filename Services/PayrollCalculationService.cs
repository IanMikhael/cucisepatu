using System.Security.Cryptography;
using System.Text.Json;
using MyKicksBuddy.Models.Payroll;

namespace MyKicksBuddy.Services;

// Pure calculation service: no SQL or HTTP state.
public sealed class PayrollCalculationService
{
    private const decimal MaxAmount = 9999999999.99m;
    private const decimal MaxQuantity = 999999999.999m;

    private static decimal Money(decimal value)
    {
        if (value < 0 || value > MaxAmount || decimal.Round(value, 2) != value)
            throw new PayrollRuleException("Nominal tidak valid atau melebihi kapasitas database.");
        return value;
    }
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public PayrollCalculation Calculate(PayrollSource s, PayrollDraftInput input)
    {
        if (s.EmployeeId == 0 || s.AttendanceId == 0 || s.EmployeeId != input.EmployeeId ||
            input.Year != s.Year || input.Month != s.Month || s.ScheduledDays < 1 ||
            s.ScheduledDays > 31 || s.Year < 2000 || s.Year > 9999 || s.Month < 1 || s.Month > 12 ||
            s.ScheduledDays > DateTime.DaysInMonth(s.Year, s.Month))
            throw new PayrollRuleException("Data employee, periode, atau absensi tidak valid.");
        var days = new[] { s.PresentDays, s.PaidSickDays, s.PaidPermissionDays, s.PaidLeaveDays,
            s.UnpaidPermissionDays, s.UnpaidAbsenceDays };
        if (days.Any(n => n < 0 || n > 31) || days.Sum() != s.ScheduledDays)
            throw new PayrollRuleException("Jumlah hari absensi tidak valid.");
        if (s.PendingCompletedWork > 0)
            throw new PayrollRuleException("Masih ada pekerjaan selesai yang belum divalidasi atau belum memiliki timestamp. Periksa penugasan karyawan.");
        if (input.Bonus is null || input.Overtime is null || input.OtherDeduction is null)
            throw new PayrollRuleException("Isi seluruh nominal tambahan dan potongan.");
        if ((input.Bonus > 0 && Clean(input.BonusReason) is null) ||
            (input.Overtime > 0 && Clean(input.OvertimeReason) is null) ||
            (input.OtherDeduction > 0 && Clean(input.DeductionReason) is null))
            throw new PayrollRuleException("Keterangan wajib untuk setiap tambahan atau potongan manual.");

        var first = new DateTime(s.Year, s.Month, 1);
        var last = first.AddMonths(1);
        if (s.Credits.GroupBy(c => c.AssignmentId).Any(g => g.Count() > 1) ||
            s.Credits.GroupBy(c => c.ItemId).Any(g => g.Count() > 1) ||
            s.Credits.Any(c => c.AssignmentId == 0 || c.ItemId == 0 || c.Qty <= 0 ||
                c.CompletedAt < first || c.CompletedAt >= last ||
                c.OrderStatus is not ("siap_diambil" or "selesai")))
            throw new PayrollRuleException("Kredit pekerjaan tidak valid. Tinjau penugasan sebelum memproses gaji.");

        var lines = new List<PayrollLine>();
        void Add(string code, string label, decimal amount, string direction = "earning",
            decimal? qty = null, decimal? rate = null, string? notes = null)
        {
            if (qty.HasValue && (qty.Value < 0 || qty.Value > MaxQuantity))
                throw new PayrollRuleException("Jumlah komponen melebihi kapasitas database.");
            if (rate.HasValue) Money(rate.Value);
            lines.Add(new PayrollLine { ComponentCode = code, ComponentLabel = label, Amount = Money(amount),
                Direction = direction, Quantity = qty, UnitAmount = rate, Notes = notes });
        }

        var baseSalary = Money(s.BaseSalary);
        var meal = Money(Money(s.MealRatePerDay) * s.PresentDays);
        var transport = Money(s.TransportAllowance);
        Add("base_salary", "Gaji pokok", baseSalary);
        Add("meal_allowance", "Uang makan", meal, qty: s.PresentDays, rate: s.MealRatePerDay);
        Add("transport_allowance", "Tunjangan transportasi", transport);
        decimal incentive = 0;
        foreach (var group in s.Credits.OrderBy(c => c.AssignmentId)
            .GroupBy(c => new { c.ServiceId, c.ServiceName, c.UnitAmount }))
        {
            var qty = group.Sum(c => (decimal)c.Qty);
            var value = Money(Money(group.Key.UnitAmount) * qty);
            incentive = Money(incentive + value);
            Add("incentive_service", "Insentif - " + group.Key.ServiceName, value,
                qty: qty, rate: group.Key.UnitAmount);
        }
        if (s.Credits.Count == 0) Add("incentive", "Insentif pengerjaan", 0);
        decimal bonus = Money(input.Bonus.Value);
        decimal overtime = Money(input.Overtime.Value);
        decimal other = Money(input.OtherDeduction.Value);
        Add("bonus", "Bonus", bonus, notes: Clean(input.BonusReason));
        Add("overtime_pay", "Upah lembur (input manual)", overtime, notes: Clean(input.OvertimeReason));

        // Project policy: round only the prorated unpaid absence amount to whole rupiah.
        // Never deduct a paid sick/permission/leave day. Cap at base salary.
        var absence = Money(Math.Min(baseSalary,
            Math.Round(baseSalary * s.UnpaidDays / s.ScheduledDays, 0, MidpointRounding.AwayFromZero)));
        Add("absence_deduction", "Potongan hari tidak dibayar", absence, "deduction", s.UnpaidDays,
            notes: "Gaji pokok x hari tidak dibayar / hari kerja terjadwal; dibulatkan ke rupiah.");
        Add("other_deduction", "Potongan lain", other, "deduction", notes: Clean(input.DeductionReason));

        var gross = Money(lines.Where(x => x.Direction == "earning").Sum(x => x.Amount));
        if (absence + other > gross)
            throw new PayrollRuleException("Total potongan melebihi gaji kotor. Periksa kembali.");
        var net = Money(gross - absence - other);
        var result = new PayrollCalculation
        {
            BaseSalary = baseSalary, MealAllowance = meal, TransportAllowance = transport,
            Incentive = incentive, Bonus = bonus, OvertimePay = overtime, AbsenceDeduction = absence,
            OtherDeduction = other, GrossPay = gross, NetPay = net, Lines = lines
        };
        // Confirm exactly what was previewed. Any source/input change invalidates the token.
        var payload = new
        {
            Source = new { s.EmployeeId, s.UserId, s.EmployeeCode, s.FullName, s.JobTitle,
                s.IsActive, s.HireDate, s.Year, s.Month, s.AttendanceId, s.ScheduledDays,
                s.PresentDays, s.PaidSickDays, s.PaidPermissionDays, s.PaidLeaveDays,
                s.UnpaidPermissionDays, s.UnpaidAbsenceDays, s.BaseSalary, s.MealRatePerDay,
                s.TransportAllowance, Credits = s.Credits.OrderBy(x => x.AssignmentId).ToArray() },
            Input = new { input.Bonus, input.Overtime, input.OtherDeduction,
                BonusReason = Clean(input.BonusReason), OvertimeReason = Clean(input.OvertimeReason),
                DeductionReason = Clean(input.DeductionReason), Notes = Clean(input.Notes) },
            Gross = gross, Net = net, Lines = lines
        };
        result.PreviewHash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payload)));
        return result;
    }
}
