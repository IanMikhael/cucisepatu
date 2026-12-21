using System.ComponentModel.DataAnnotations;

namespace MyKicksBuddy.Models.Payroll;

public sealed class EmployeeRecord
{
    public ulong Id { get; set; }
    public ulong? UserId { get; set; }
    public string EmployeeCode { get; set; } = "";
    public string FullName { get; set; } = "";
    public string JobTitle { get; set; } = "";
    public string? Phone { get; set; }
    public DateTime? HireDate { get; set; }
    public decimal BaseSalary { get; set; }
    public decimal MealRatePerDay { get; set; }
    public decimal MonthlyTransportAllowance { get; set; }
    public bool IsActive { get; set; }
    public string? AccountName { get; set; }
}

public sealed class EmployeeForm
{
    public ulong Id { get; set; }

    [Display(Name = "Kode karyawan")]
    [Required(ErrorMessage = "Kode karyawan wajib diisi.")]
    [StringLength(30, ErrorMessage = "Maksimal 30 karakter.")]
    [RegularExpression(@"^[A-Za-z0-9][A-Za-z0-9_-]{0,29}$",
        ErrorMessage = "Gunakan huruf, angka, garis bawah, atau tanda hubung.")]
    public string EmployeeCode { get; set; } = "";

    [Display(Name = "Nama lengkap")]
    [Required(ErrorMessage = "Nama lengkap wajib diisi.")]
    [StringLength(150, ErrorMessage = "Maksimal 150 karakter.")]
    public string FullName { get; set; } = "";

    [Display(Name = "Jabatan")]
    [Required(ErrorMessage = "Jabatan wajib diisi.")]
    [StringLength(100, ErrorMessage = "Maksimal 100 karakter.")]
    public string JobTitle { get; set; } = "";

    [Display(Name = "Nomor HP (opsional)")]
    [StringLength(20, ErrorMessage = "Maksimal 20 karakter.")]
    public string? Phone { get; set; }

    [Display(Name = "Tanggal mulai kerja (opsional)")]
    [DataType(DataType.Date)]
    public DateTime? HireDate { get; set; }

    [Display(Name = "Akun staf (opsional)")]
    public ulong? UserId { get; set; }

    [Display(Name = "Gaji pokok bulanan (Rp)")]
    [Required(ErrorMessage = "Gaji pokok wajib diisi.")]
    [Range(typeof(decimal), "0", "9999999999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "Nominal gaji pokok tidak valid.")]
    public decimal? BaseSalary { get; set; } = 0;

    [Display(Name = "Uang makan per hari hadir (Rp)")]
    [Range(typeof(decimal), "0", "9999999999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "Nominal uang makan tidak valid.")]
    public decimal MealRatePerDay { get; set; }

    [Display(Name = "Tunjangan transportasi bulanan (Rp)")]
    [Range(typeof(decimal), "0", "9999999999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "Nominal transportasi tidak valid.")]
    public decimal MonthlyTransportAllowance { get; set; }

    public static EmployeeForm FromRecord(EmployeeRecord e) => new()
    {
        Id = e.Id,
        UserId = e.UserId,
        EmployeeCode = e.EmployeeCode,
        FullName = e.FullName,
        JobTitle = e.JobTitle,
        Phone = e.Phone,
        HireDate = e.HireDate,
        BaseSalary = e.BaseSalary,
        MealRatePerDay = e.MealRatePerDay,
        MonthlyTransportAllowance = e.MonthlyTransportAllowance
    };
}

public sealed class EmployeeAccountOption
{
    public ulong Id { get; set; }
    public string FullName { get; set; } = "";
    public string Role { get; set; } = "";
    public bool IsActive { get; set; }
}

public sealed class EmployeeIndexViewModel
{
    public IReadOnlyList<EmployeeRecord> Employees { get; set; } = Array.Empty<EmployeeRecord>();
    public string Search { get; set; } = "";
    public string Status { get; set; } = "all";
    public int Total { get; set; }
    public int Active { get; set; }
    public int Inactive { get; set; }
}
