using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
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
    private readonly FixedPayrollRepository _repository;
    private readonly ILogger<PayrollController> _logger;
    private readonly PayrollProofStore _proofs;
    private readonly IWebHostEnvironment _env;
    public PayrollController(FixedPayrollRepository repository, ILogger<PayrollController> logger,
        PayrollProofStore proofs, IWebHostEnvironment env)
    { _repository = repository; _logger = logger; _proofs = proofs; _env = env; }

    [HttpGet]
    public async Task<IActionResult> Index(int? year, int? month, string? period, string? status, ulong? paymentId, CancellationToken ct)
    {
        if (!TryAdminId(out _)) return Forbid();
        var today = FixedPayrollPeriod.Today;
        var y = year ?? today.Year;
        var m = month ?? today.Month;
        if (!string.IsNullOrWhiteSpace(period))
        {
            if (period.Length != 7 || !DateTime.TryParseExact(period + "-01", "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                return BadRequest("Periode tidak valid.");
            y = parsed.Year;
            m = parsed.Month;
        }
        if (!ModelState.IsValid || !FixedPayrollPeriod.IsValid(y, m))
            return BadRequest("Periode tidak valid.");
        try
        {
            var model = await _repository.ListAsync(y, m, ct);
            model.Filter = NormalizeFilter(status);
            if (paymentId.HasValue)
            {
                var record = await _repository.PaymentAsync(paymentId.Value, ct);
                if (record is null || record.Year != y || record.Month != m) return NotFound();
                model.Payment = new FixedPayrollPaymentViewModel
                {
                    Record = record, Filter = model.Filter, Development = _env.IsDevelopment()
                };
            }
            return View(model);
        }
        catch (MySqlException ex)
        {
            _logger.LogError("Penggajian tetap gagal dimuat (MySQL {Code})", ex.Number);
            return StatusCode(503, "Penggajian tidak dapat dimuat. Pastikan migrasi database telah diterapkan.");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Process(int year, int month, bool confirmHistorical, CancellationToken ct)
    {
        if (!TryAdminId(out var admin)) return Forbid();
        if (!ModelState.IsValid || !FixedPayrollPeriod.IsValid(year, month))
            return BadRequest("Periode tidak valid.");
        try
        {
            var count = await _repository.ProcessAsync(year, month, confirmHistorical, admin, ct);
            TempData["Success"] = count > 0
                ? $"Gaji {count} kasir berhasil diproses. Belum ada pembayaran yang dicatat."
                : "Tidak ada gaji baru yang perlu diproses pada periode ini.";
        }
        catch (FixedPayrollRuleException ex) { TempData["Error"] = ex.Message; }
        catch (MySqlException ex)
        {
            _logger.LogError("Proses penggajian tetap membutuhkan peninjauan (MySQL {Code})", ex.Number);
            TempData["Error"] = "Proses belum dapat dikonfirmasi. Periksa daftar penggajian sebelum mencoba lagi.";
        }
        return RedirectToAction(nameof(Index), new { year, month });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(7 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 6 * 1024 * 1024)]
    public async Task<IActionResult> Pay(FixedPayrollPaymentInput input, CancellationToken ct)
    {
        if (!TryAdminId(out var admin)) return Forbid();
        if (input.Id == 0 || !FixedPayrollPeriod.IsValid(input.Year, input.Month))
            return BadRequest("Data penggajian tidak valid.");
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Periksa metode, tanggal, nominal, serta data rekening pembayaran.";
            return PaymentBack(input, false);
        }

        string? proofKey = null;
        try
        {
            var record = await _repository.PaymentAsync(input.Id, ct);
            if (record is null || record.Year != input.Year || record.Month != input.Month) return NotFound();
            var development = _env.IsDevelopment();
            var (date, destination) = FixedPayrollPaymentRules.Validate(
                record, input, FixedPayrollPeriod.Today, development);
            proofKey = await _proofs.SaveAsync(input.Proof, ct);
            await _repository.RecordPaymentAsync(record, input.Method!, date, destination,
                proofKey, admin, development, ct);
            TempData["Success"] = development
                ? "Simulasi pembayaran gaji berhasil dicatat. Slip simulasi tersedia."
                : "Pembayaran gaji berhasil dicatat. Slip gaji tersedia.";
            return PaymentBack(input, true);
        }
        catch (FixedPayrollRuleException ex)
        {
            // Rule failures cannot be a successful update by this request.
            _proofs.TryDelete(proofKey);
            TempData["Error"] = ex.Message;
        }
        catch (PayrollRuleException ex)
        {
            _proofs.TryDelete(proofKey);
            TempData["Error"] = ex.Message;
        }
        catch (MySqlException ex)
        {
            // The outcome may be ambiguous after a connection failure. Keep any
            // proof private so a committed database record never loses its file.
            _logger.LogError("Pembayaran gaji tetap membutuhkan peninjauan (MySQL {Code})", ex.Number);
            TempData["Error"] = "Status pembayaran belum dapat dikonfirmasi. Periksa catatan sebelum mencoba lagi.";
        }
        catch (IOException)
        {
            _logger.LogError("Penyimpanan bukti gaji tetap gagal.");
            TempData["Error"] = "Bukti pembayaran tidak dapat disimpan.";
        }
        catch (UnauthorizedAccessException)
        {
            _logger.LogError("Akses penyimpanan bukti gaji tetap ditolak.");
            TempData["Error"] = "Penyimpanan bukti tidak dapat diakses.";
        }
        return PaymentBack(input, false);
    }

    [HttpGet]
    public async Task<IActionResult> Slip(ulong id, CancellationToken ct)
    {
        if (!TryAdminId(out _)) return Forbid();
        if (!ModelState.IsValid || id == 0) return BadRequest("Penggajian tidak valid.");
        try
        {
            var record = await _repository.PaymentAsync(id, ct);
            if (record is null) return NotFound();
            if (!record.IsPaid) return StatusCode(409, "Slip hanya tersedia setelah gaji dibayar.");
            ct.ThrowIfCancellationRequested();
            var bytes = FixedPayrollSlipPdf.Create(record);
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Cache-Control"] = "no-store, private";
            return File(bytes, "application/pdf", FixedPayrollSlipPdf.FileName(record));
        }
        catch (FixedPayrollRuleException ex) { return StatusCode(409, ex.Message); }
        catch (MySqlException ex)
        {
            _logger.LogError("Slip gaji tetap gagal dimuat (MySQL {Code})", ex.Number);
            return StatusCode(503, "Slip tidak dapat dimuat.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError("PDF gaji tetap gagal dibuat. Jenis kesalahan: {Type}", ex.GetType().Name);
            return StatusCode(500, "Slip tidak dapat dibuat. Hubungi admin teknis.");
        }
    }

    [HttpGet]
    public async Task<IActionResult> DownloadProof(ulong id, CancellationToken ct)
    {
        if (!TryAdminId(out _)) return Forbid();
        if (!ModelState.IsValid || id == 0) return BadRequest("Penggajian tidak valid.");
        try
        {
            var record = await _repository.PaymentAsync(id, ct);
            if (record is null || !record.IsPaid || string.IsNullOrWhiteSpace(record.PaymentProofPath))
                return NotFound();
            var stream = _proofs.Open(record.PaymentProofPath);
            if (stream is null) return NotFound("Bukti pembayaran tidak tersedia.");
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Cache-Control"] = "no-store, private";
            return File(stream, "application/octet-stream", "bukti-gaji-tetap-" +
                id.ToString(CultureInfo.InvariantCulture) + Path.GetExtension(record.PaymentProofPath));
        }
        catch (IOException) { return NotFound("Bukti pembayaran tidak tersedia."); }
        catch (UnauthorizedAccessException) { return NotFound(); }
        catch (MySqlException ex)
        {
            _logger.LogError("Bukti gaji tetap gagal dimuat (MySQL {Code})", ex.Number);
            return StatusCode(503, "Bukti tidak dapat dimuat.");
        }
    }

    [HttpGet]
    public async Task<IActionResult> Recap(int year, int month, string? status, CancellationToken ct)
    {
        if (!TryAdminId(out _)) return Forbid();
        var filter = string.IsNullOrEmpty(status) ? "all" : status;
        if (!ModelState.IsValid || !FixedPayrollPeriod.IsValid(year, month) ||
            !FixedPayrollRecapPdf.IsValidFilter(filter))
            return BadRequest("Periode atau filter laporan tidak valid.");
        try
        {
            // Same period snapshot and status filter that power the A8 dashboard.
            var model = await _repository.ListAsync(year, month, ct);
            model.Filter = filter;
            ct.ThrowIfCancellationRequested();
            var now = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime;
            var bytes = FixedPayrollRecapPdf.Create(model, _env.IsDevelopment(),
                User.Identity?.Name ?? "Owner", now);
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Cache-Control"] = "no-store, private";
            return File(bytes, "application/pdf", FixedPayrollRecapPdf.FileName(model));
        }
        catch (FixedPayrollRuleException ex) { return StatusCode(409, ex.Message); }
        catch (MySqlException ex)
        {
            _logger.LogError("Rekap gaji tetap gagal dimuat (MySQL {Code})", ex.Number);
            return StatusCode(503, "Rekap tidak dapat dimuat.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError("PDF rekap gaji tetap gagal dibuat. Jenis kesalahan: {Type}", ex.GetType().Name);
            return StatusCode(500, "Rekap tidak dapat dibuat. Hubungi admin teknis.");
        }
    }

    private static string NormalizeFilter(string? filter) => filter is "paid" or "unpaid" ? filter : "all";

    private IActionResult PaymentBack(FixedPayrollPaymentInput input, bool success)
        => RedirectToAction(nameof(Index), new
        {
            year = input.Year, month = input.Month,
            status = success ? "all" : NormalizeFilter(input.Filter),
            paymentId = input.Id
        });

    private bool TryAdminId(out ulong id) =>
        ulong.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out id) && id > 0;
}
