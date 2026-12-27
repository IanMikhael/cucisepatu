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
public sealed class IncentivesController : Controller
{
    private readonly IncentiveRepository _repository;
    private readonly ILogger<IncentivesController> _logger;
    public IncentivesController(IncentiveRepository repository, ILogger<IncentivesController> logger)
    {
        _repository = repository; _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) => View(await _repository.RatesAsync(ct));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(IncentiveRateForm form, CancellationToken ct)
    {
        if (!ulong.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var admin) || admin == 0)
            return Forbid();
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Isi layanan, nominal rupiah bulat, dan tanggal berlaku yang valid.";
            return RedirectToAction(nameof(Index));
        }
        try
        {
            await _repository.AddRateAsync(form, admin, ct);
            TempData["Success"] = "Tarif insentif berhasil ditambahkan.";
        }
        catch (WorkRuleException ex) { TempData["Error"] = ex.Message; }
        catch (MySqlException ex) when (ex.Number == 1062)
        { TempData["Error"] = "Tarif untuk layanan dan tanggal tersebut sudah ada."; }
        catch (MySqlException ex)
        {
            _logger.LogError("Gagal menyimpan tarif. Kode MySQL: {ErrorCode}", ex.Number);
            TempData["Error"] = "Tarif gagal disimpan. Silakan coba lagi.";
        }
        return RedirectToAction(nameof(Index));
    }
}
