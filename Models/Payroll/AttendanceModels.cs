using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace MyKicksBuddy.Models.Payroll;

public static class AttendancePeriod
{
    public static DateTime Today => DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Date;
    public static bool IsValid(int year, int month) =>
        year >= 2000 && year <= Today.Year && month >= 1 && month <= 12 &&
        (year < Today.Year || month <= Today.Month);

    public static DateTime LastDay(int year, int month) =>
        new(year, month, DateTime.DaysInMonth(year, month));

    public static int AvailableDays(int year, int month, DateTime? hireDate)
    {
        var first = new DateTime(year, month, 1);
        var last = LastDay(year, month);
        if (hireDate.HasValue && hireDate.Value.Date > first) first = hireDate.Value.Date;
        return Math.Max(0, (last - first).Days + 1);
    }

    public static string Label(int year, int month) =>
        new DateTime(year, month, 1).ToString("MMMM yyyy", CultureInfo.GetCultureInfo("id-ID"));
}

public sealed class AttendanceRow
{
    public ulong EmployeeId { get; set; }
    public ulong? AttendanceId { get; set; }
    public string EmployeeCode { get; set; } = "";
    public string FullName { get; set; } = "";
    public string JobTitle { get; set; } = "";
    public DateTime? HireDate { get; set; }
    public bool IsActive { get; set; }
    public bool IsLocked { get; set; }
    public int ScheduledDays { get; set; }
    public int PresentDays { get; set; }
    public int PaidSickDays { get; set; }
    public int PaidPermissionDays { get; set; }
    public int PaidLeaveDays { get; set; }
    public int UnpaidPermissionDays { get; set; }
    public int UnpaidAbsenceDays { get; set; }
    public string? Notes { get; set; }
    public int UnpaidDays => UnpaidPermissionDays + UnpaidAbsenceDays;
}

public sealed class AttendanceIndexViewModel
{
    public int Year { get; set; }
    public int Month { get; set; }
    public IReadOnlyList<AttendanceRow> Rows { get; set; } = Array.Empty<AttendanceRow>();
}

public sealed class AttendanceForm : IValidatableObject
{
    [Range(1, 12)] public int Month { get; set; }
    [Range(2000, 9999)] public int Year { get; set; }
    public ulong EmployeeId { get; set; }
    [Display(Name = "Hari kerja terjadwal")]
    [Required(ErrorMessage = "Hari kerja terjadwal wajib diisi.")]
    [Range(1, 31, ErrorMessage = "Isi antara 1 dan 31 hari.")]
    public int? ScheduledDays { get; set; }
    [Display(Name = "Hadir")]
    [Required(ErrorMessage = "Isi jumlah hari, termasuk 0.")]
    [Range(0, 31, ErrorMessage = "Isi antara 0 dan 31 hari.")]
    public int? PresentDays { get; set; } = 0;
    [Display(Name = "Sakit (dibayar)")]
    [Required(ErrorMessage = "Isi jumlah hari, termasuk 0.")]
    [Range(0, 31, ErrorMessage = "Isi antara 0 dan 31 hari.")]
    public int? PaidSickDays { get; set; } = 0;
    [Display(Name = "Izin (dibayar)")]
    [Required(ErrorMessage = "Isi jumlah hari, termasuk 0.")]
    [Range(0, 31, ErrorMessage = "Isi antara 0 dan 31 hari.")]
    public int? PaidPermissionDays { get; set; } = 0;
    [Display(Name = "Cuti (dibayar)")]
    [Required(ErrorMessage = "Isi jumlah hari, termasuk 0.")]
    [Range(0, 31, ErrorMessage = "Isi antara 0 dan 31 hari.")]
    public int? PaidLeaveDays { get; set; } = 0;
    [Display(Name = "Izin (tidak dibayar)")]
    [Required(ErrorMessage = "Isi jumlah hari, termasuk 0.")]
    [Range(0, 31, ErrorMessage = "Isi antara 0 dan 31 hari.")]
    public int? UnpaidPermissionDays { get; set; } = 0;
    [Display(Name = "Alfa / tanpa keterangan")]
    [Required(ErrorMessage = "Isi jumlah hari, termasuk 0.")]
    [Range(0, 31, ErrorMessage = "Isi antara 0 dan 31 hari.")]
    public int? UnpaidAbsenceDays { get; set; } = 0;
    [Display(Name = "Catatan (opsional)")]
    [StringLength(500, ErrorMessage = "Maksimal 500 karakter.")]
    public string? Notes { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!AttendancePeriod.IsValid(Year, Month))
            yield return new ValidationResult("Periode tidak valid atau belum berlangsung.");
        else if (ScheduledDays > DateTime.DaysInMonth(Year, Month))
            yield return new ValidationResult("Hari kerja melebihi jumlah hari dalam bulan.", new[] { nameof(ScheduledDays) });
        if (EmployeeId == 0)
            yield return new ValidationResult("Karyawan tidak valid.");
        int? total = PresentDays + PaidSickDays + PaidPermissionDays + PaidLeaveDays + UnpaidPermissionDays + UnpaidAbsenceDays;
        if (ScheduledDays.HasValue && total.HasValue && total.Value != ScheduledDays.Value)
            yield return new ValidationResult("Jumlah seluruh kategori absensi harus sama dengan hari kerja terjadwal.");
    }

    public static AttendanceForm FromRow(AttendanceRow row, int year, int month) => new()
    {
        EmployeeId = row.EmployeeId, Year = year, Month = month,
        ScheduledDays = row.AttendanceId.HasValue ? row.ScheduledDays : null,
        PresentDays = row.PresentDays, PaidSickDays = row.PaidSickDays,
        PaidPermissionDays = row.PaidPermissionDays, PaidLeaveDays = row.PaidLeaveDays,
        UnpaidPermissionDays = row.UnpaidPermissionDays, UnpaidAbsenceDays = row.UnpaidAbsenceDays,
        Notes = row.Notes
    };
}

public enum AttendanceSaveResult { Saved, NotFound, Locked, InvalidSchedule }
