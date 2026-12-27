using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using MyKicksBuddy.Models.Payroll;
using MyKicksBuddy.Repositories;
using MyKicksBuddy.Services;
using MySqlConnector;

namespace MyKicksBuddy.Controllers;

[Authorize(Roles = "admin")]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class PayrollDocumentsController : Controller
{
    private readonly PayrollRepository _repo;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<PayrollDocumentsController> _log;

    public PayrollDocumentsController(PayrollRepository repo, IWebHostEnvironment env,
        ILogger<PayrollDocumentsController> log)
    { _repo = repo; _env = env; _log = log; }

    [HttpGet]
    [NonAction] // Superseded by fixed monthly payroll.
    public async Task<IActionResult> History(int? year, ulong? employeeId, CancellationToken ct)
    {
        if (!Admin()) return Forbid();
        var y = year ?? AttendancePeriod.Today.Year;
        if (!ModelState.IsValid || y < 2000 || y > AttendancePeriod.Today.Year || employeeId == 0)
            return BadRequest("Tahun atau karyawan tidak valid.");
        try
        {
            var rows = await _repo.PaidHistoryAsync(y, employeeId, ct);
            return View(new PayrollHistoryModel { Year = y, EmployeeId = employeeId, Rows = rows });
        }
        catch (MySqlException ex)
        {
            _log.LogError("Riwayat payroll gagal dimuat (MySQL {Code})", ex.Number);
            return StatusCode(503, "Riwayat tidak dapat dimuat. Silakan coba lagi.");
        }
    }

    [HttpGet]
    public async Task<IActionResult> Slip(ulong id, CancellationToken ct)
    {
        if (!Admin()) return Forbid();
        if (!ModelState.IsValid || id == 0) return BadRequest("Payroll tidak valid.");
        try
        {
            var model = await _repo.DetailAsync(id, ct);
            if (model is null) return NotFound();
            if (model.Payroll.Status != "paid")
                return StatusCode(409, "Slip hanya tersedia untuk payroll yang sudah dibayar.");
            ct.ThrowIfCancellationRequested();
            var bytes = PayrollSlipPdf.Create(model, _env.IsDevelopment());
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Cache-Control"] = "no-store, private";
            return File(bytes, "application/pdf", PayrollSlipPdf.FileName(model.Payroll));
        }
        catch (PayrollRuleException ex)
        { return StatusCode(409, ex.Message); }
        catch (MySqlException ex)
        {
            _log.LogError("Slip payroll gagal dimuat (MySQL {Code})", ex.Number);
            return StatusCode(503, "Slip tidak dapat dimuat. Silakan coba lagi.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Do not include employee data, the PDF or exception text in application logs.
            _log.LogError("PDF slip gagal dibuat. Jenis kesalahan: {Type}", ex.GetType().Name);
            return StatusCode(500, "Slip tidak dapat dibuat. Hubungi admin teknis.");
        }
    }

    [HttpGet]
    [NonAction] // Superseded by fixed monthly payroll.
    public async Task<IActionResult> Recap(int year, int month, string? status, CancellationToken ct)
    {
        if (!Admin()) return Forbid();
        var filter = string.IsNullOrWhiteSpace(status) ? "all" : status;
        if (!ModelState.IsValid || !AttendancePeriod.IsValid(year, month) || !PayrollRecapPdf.IsValidFilter(filter))
            return BadRequest("Periode atau filter status tidak valid.");
        try
        {
            // One consistent read uses the same data and scope as the dashboard.
            var model = await _repo.ListAsync(year, month, ct);
            model.Filter = filter;
            ct.ThrowIfCancellationRequested();
            var nowWib = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime;
            var bytes = PayrollRecapPdf.Create(model, _env.IsDevelopment(), nowWib);
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Cache-Control"] = "no-store, private";
            return File(bytes, "application/pdf", PayrollRecapPdf.FileName(model));
        }
        catch (PayrollRuleException ex)
        { return StatusCode(409, ex.Message); }
        catch (MySqlException ex)
        {
            _log.LogError("Rekap payroll gagal dimuat (MySQL {Code})", ex.Number);
            return StatusCode(503, "Rekap tidak dapat dimuat. Silakan coba lagi.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.LogError("PDF rekap gagal dibuat. Jenis kesalahan: {Type}", ex.GetType().Name);
            return StatusCode(500, "Rekap tidak dapat dibuat. Hubungi admin teknis.");
        }
    }

    private bool Admin() => ulong.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id > 0;
}
