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
public sealed class WorkAssignmentsController : Controller
{
    private readonly IncentiveRepository _repository;
    private readonly ILogger<WorkAssignmentsController> _logger;
    public WorkAssignmentsController(IncentiveRepository repository, ILogger<WorkAssignmentsController> logger)
    { _repository = repository; _logger = logger; }

    [HttpGet]
    public async Task<IActionResult> Index(string? q, string? status, CancellationToken ct)
    {
        var search = (q ?? "").Trim();
        if (search.Length > 30) search = search[..30];
        var filter = status is "unassigned" or "assigned" or "validated" or "void" ? status : "all";
        return View(await _repository.WorkAsync(search, filter, ct));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(ulong id, CancellationToken ct)
    {
        var model = await _repository.DetailAsync(id, ct);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Assign(ulong itemId, ulong employeeId, string? notes, CancellationToken ct) =>
        ExecuteAsync(itemId, employeeId, "Penugasan berhasil disimpan.", async admin =>
        {
            if (notes?.Length > 500) throw new WorkRuleException("Catatan maksimal 500 karakter.");
            await _repository.AssignAsync(itemId, employeeId, string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(), admin, ct);
        });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> ValidateWork(ulong itemId, ulong employeeId, CancellationToken ct) =>
        ExecuteAsync(itemId, employeeId, "Pekerjaan berhasil divalidasi. Tarif dan jumlah insentif telah disimpan.", admin =>
            _repository.ValidateAsync(itemId, employeeId, admin, ct));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Void(ulong itemId, ulong employeeId, string? reason, CancellationToken ct) =>
        ExecuteAsync(itemId, employeeId, "Penugasan dibatalkan. Kredit tidak masuk payroll.", admin =>
        {
            var text = (reason ?? "").Trim();
            if (text.Length < 1 || text.Length > 500) throw new WorkRuleException("Alasan pembatalan wajib diisi (maksimal 500 karakter).");
            return _repository.VoidAsync(itemId, employeeId, text, ct);
        });

    private async Task<IActionResult> ExecuteAsync(ulong itemId, ulong employeeId, string success, Func<ulong, Task> action)
    {
        if (!ulong.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var admin) || admin == 0)
            return Forbid();
        if (!ModelState.IsValid || itemId == 0 || employeeId == 0)
        {
            TempData["Error"] = "Pilih karyawan dan item POS yang valid.";
            return RedirectToAction(nameof(Edit), new { id = itemId });
        }
        try
        {
            await action(admin);
            TempData["Success"] = success;
        }
        catch (WorkRuleException ex) { TempData["Error"] = ex.Message; }
        catch (MySqlException ex)
        {
            _logger.LogError("Gagal menyimpan penugasan. Kode MySQL: {ErrorCode}", ex.Number);
            TempData["Error"] = "Penugasan gagal disimpan. Muat ulang halaman dan coba lagi.";
        }
        return RedirectToAction(nameof(Edit), new { id = itemId });
    }
}
