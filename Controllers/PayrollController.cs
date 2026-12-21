using System.Security.Claims;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MyKicksBuddy.Models.Payroll;
using MyKicksBuddy.Repositories;
using MyKicksBuddy.Services;
using MySqlConnector;

namespace MyKicksBuddy.Controllers;

[Authorize(Roles = "admin")]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class PayrollController : Controller
{
    private readonly PayrollRepository _repository;
    private readonly PayrollCalculationService _calculator;
    private readonly ILogger<PayrollController> _logger;
    private readonly IWebHostEnvironment _env;
    public PayrollController(PayrollRepository repository, PayrollCalculationService calculator, ILogger<PayrollController> logger, IWebHostEnvironment env)
    { _repository = repository; _calculator = calculator; _logger = logger; _env = env; }

    [HttpGet]
    public async Task<IActionResult> Index(int? year, int? month, string? period, string? status, ulong? operationId, CancellationToken ct)
    {
        var y = year ?? AttendancePeriod.Today.Year;
        var m = month ?? AttendancePeriod.Today.Month;
        if (!string.IsNullOrWhiteSpace(period))
        {
            if (period.Length != 7 || !DateTime.TryParseExact(period + "-01", "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var parsed))
                return BadRequest("Periode tidak valid.");
            y = parsed.Year;
            m = parsed.Month;
        }
        if (!ModelState.IsValid || !AttendancePeriod.IsValid(y, m)) return BadRequest("Periode tidak valid.");
        var model = await _repository.ListAsync(y, m, ct);
        model.Filter = status is "paid" or "unpaid" or "unprocessed" ? status : "all";
        if (operationId.HasValue)
        {
            var detail = await _repository.DetailAsync(operationId.Value, ct);
            if (detail is null || detail.Payroll.Year != y || detail.Payroll.Month != m) return NotFound();
            if (detail.Payroll.Status is not ("draft" or "approved"))
                return RedirectToAction(nameof(Detail), new { id = operationId.Value });
            ViewBag.PayrollOperation = detail;
            ViewBag.PayrollDevelopment = _env.IsDevelopment();
        }
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Process(ulong id, int year, int month, CancellationToken ct)
    {
        if (!ModelState.IsValid || !AttendancePeriod.IsValid(year, month) || id == 0)
            return BadRequest("Karyawan atau periode tidak valid.");
        return await ProcessViewAsync(new PayrollDraftInput { EmployeeId = id, Year = year, Month = month }, false, ct);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Preview([Bind(Prefix = "Input")] PayrollDraftInput input, CancellationToken ct)
    {
        // This request is read-only. Clear stale user confirmation and hash.
        input.Confirm = false;
        input.PreviewHash = null;
        ModelState.Remove("Input.Confirm"); ModelState.Remove("Input.PreviewHash");
        return ProcessViewAsync(input, true, ct);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateDraft([Bind(Prefix = "Input")] PayrollDraftInput input, CancellationToken ct)
    {
        if (!TryAdminId(out var admin)) return Forbid();
        if (ModelState.IsValid)
        {
            try
            {
                var id = await _repository.CreateDraftAsync(input, admin, ct);
                TempData["Success"] = "Draft payroll berhasil disimpan. Belum ada pembayaran gaji.";
                return RedirectToAction(nameof(Detail), new { id });
            }
            catch (PayrollRuleException ex) { ModelState.AddModelError("", ex.Message); }
            catch (MySqlException ex) when (ex.Number == 1062)
            { ModelState.AddModelError("", "Payroll periode ini sudah ada."); }
            catch (MySqlException ex)
            {
                _logger.LogError("Gagal membuat draft payroll. Kode MySQL: {ErrorCode}", ex.Number);
                ModelState.AddModelError("", "Draft gagal disimpan. Tidak ada perubahan sebagian; silakan hitung ulang.");
            }
        }
        input.Confirm = false; input.PreviewHash = null;
        ModelState.Remove("Input.Confirm"); ModelState.Remove("Input.PreviewHash");
        return await ProcessViewAsync(input, false, ct);
    }

    private async Task<IActionResult> ProcessViewAsync(PayrollDraftInput input, bool preview, CancellationToken ct)
    {
        if (input.EmployeeId == 0 || !AttendancePeriod.IsValid(input.Year, input.Month))
            return BadRequest("Karyawan atau periode tidak valid.");
        try
        {
            var source = await _repository.PreviewSourceAsync(input.EmployeeId, input.Year, input.Month, ct);
            PayrollCalculation? calculation = null;
            if (preview && ModelState.IsValid)
            {
                try
                {
                    calculation = _calculator.Calculate(source, input);
                    input.PreviewHash = calculation.PreviewHash;
                }
                catch (PayrollRuleException ex) { ModelState.AddModelError("", ex.Message); }
            }
            return View("Process", new PayrollProcessModel { Source = source, Input = input, Calculation = calculation });
        }
        catch (PayrollRuleException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Index), new { year = input.Year, month = input.Month });
        }
        catch (MySqlException ex)
        {
            _logger.LogError("Gagal mengambil sumber payroll. Kode MySQL: {ErrorCode}", ex.Number);
            TempData["Error"] = "Data tidak dapat dimuat. Silakan coba lagi.";
            return RedirectToAction(nameof(Index), new { year = input.Year, month = input.Month });
        }
    }

    [HttpGet]
    public async Task<IActionResult> Detail(ulong id, CancellationToken ct)
    {
        var model = await _repository.DetailAsync(id, ct);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelDraft(ulong id, ulong employeeId, bool confirm, CancellationToken ct)
    {
        if (!TryAdminId(out _)) return Forbid();
        if (!ModelState.IsValid || id == 0 || employeeId == 0 || !confirm)
        {
            TempData["Error"] = "Konfirmasi pembatalan draft wajib diisi.";
            return RedirectToAction(nameof(Detail), new { id });
        }
        try
        {
            var p = await _repository.CancelDraftAsync(id, employeeId, ct);
            TempData["Success"] = "Draft dibatalkan. Absensi dan kredit pekerjaan periode ini dapat diproses kembali.";
            return RedirectToAction(nameof(Index), new { year = p.Year, month = p.Month });
        }
        catch (PayrollRuleException ex) { TempData["Error"] = ex.Message; }
        catch (MySqlException ex)
        {
            _logger.LogError("Gagal membatalkan draft. Kode MySQL: {ErrorCode}", ex.Number);
            TempData["Error"] = "Draft tidak dapat dibatalkan. Silakan coba lagi.";
        }
        return RedirectToAction(nameof(Detail), new { id });
    }

    private bool TryAdminId(out ulong admin) =>
        ulong.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out admin) && admin > 0;
}
