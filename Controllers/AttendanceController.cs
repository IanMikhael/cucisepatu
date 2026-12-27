using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MyKicksBuddy.Models.Payroll;
using MyKicksBuddy.Repositories;
using MySqlConnector;

namespace MyKicksBuddy.Controllers;

[Authorize(Roles = "admin")]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
// Retained source for archive/reference only; no legacy routes are exposed.
[NonController]
public sealed class AttendanceController : Controller
{
    private readonly AttendanceRepository _repository;
    private readonly ILogger<AttendanceController> _logger;
    public AttendanceController(AttendanceRepository repository, ILogger<AttendanceController> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? year, int? month, CancellationToken ct)
    {
        var today = AttendancePeriod.Today;
        var y = year ?? today.Year;
        var m = month ?? today.Month;
        if (!ModelState.IsValid || !AttendancePeriod.IsValid(y, m)) return BadRequest("Periode tidak valid.");
        return View(new AttendanceIndexViewModel
        {
            Year = y, Month = m, Rows = await _repository.ListAsync(y, m, ct)
        });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(ulong id, int year, int month, CancellationToken ct)
    {
        if (!ModelState.IsValid || !AttendancePeriod.IsValid(year, month)) return BadRequest("Periode tidak valid.");
        var row = await _repository.FindAsync(id, year, month, ct);
        if (row is null) return NotFound();
        return FormView(row, AttendanceForm.FromRow(row, year, month));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(AttendanceForm form, CancellationToken ct)
    {
        if (!ulong.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var adminId) || adminId == 0)
            return Forbid();
        if (!AttendancePeriod.IsValid(form.Year, form.Month) || form.EmployeeId == 0)
            return BadRequest("Karyawan atau periode tidak valid.");

        var row = await _repository.FindAsync(form.EmployeeId, form.Year, form.Month, ct);
        if (row is null) return NotFound();
        if (row.IsLocked) return Conflict("Absensi terkunci karena payroll periode ini sudah dibuat.");

        if (form.ScheduledDays > AttendancePeriod.AvailableDays(form.Year, form.Month, row.HireDate))
            ModelState.AddModelError(nameof(AttendanceForm.ScheduledDays), "Hari kerja melebihi hari kalender sejak tanggal mulai kerja dalam periode ini.");
        if (ModelState.IsValid)
        {
            try
            {
                var result = await _repository.SaveAsync(form, adminId, ct);
                if (result == AttendanceSaveResult.NotFound) return NotFound();
                if (result == AttendanceSaveResult.Locked) return Conflict("Absensi terkunci karena payroll periode ini sudah dibuat.");
                if (result == AttendanceSaveResult.InvalidSchedule)
                    ModelState.AddModelError(nameof(AttendanceForm.ScheduledDays), "Hari kerja terjadwal tidak valid.");
                else
                {
                    TempData["Success"] = "Rekap absensi berhasil disimpan.";
                    return RedirectToAction(nameof(Index), new { year = form.Year, month = form.Month });
                }
            }
            catch (MySqlException ex)
            {
                _logger.LogError("Gagal menyimpan absensi. Kode MySQL: {ErrorCode}", ex.Number);
                ModelState.AddModelError("", "Absensi gagal disimpan. Silakan coba lagi.");
            }
        }
        return FormView(row, form);
    }

    private IActionResult FormView(AttendanceRow row, AttendanceForm form)
    {
        ViewBag.Employee = row;
        return View("Form", form);
    }
}
