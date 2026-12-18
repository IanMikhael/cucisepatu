using System.Data.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MyKicksBuddy.Models.Tracking;
using MyKicksBuddy.Repositories;
using MyKicksBuddy.Services;

namespace MyKicksBuddy.Controllers;

[AllowAnonymous]
[Route("Tracking")]
[ResponseCache(
    Duration = 0,
    Location = ResponseCacheLocation.None,
    NoStore = true)]
public class TrackingController : Controller
{
    private readonly TrackingRepository _repository;
    private readonly TrackingPresentationService _presentation;
    private readonly ILogger<TrackingController> _logger;

    public TrackingController(
        TrackingRepository repository,
        TrackingPresentationService presentation,
        ILogger<TrackingController> logger)
    {
        _repository = repository;
        _presentation = presentation;
        _logger = logger;
    }

    [HttpGet("")]
    public IActionResult Index()
    {
        return View(new TrackingSearchModel());
    }

    [HttpPost("Detail")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("TrackingLookup")]
    public async Task<IActionResult> Detail(
        [FromForm] TrackingSearchModel input,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View("Index", input);
        }

        try
        {
            var order = await _repository.FindOrderAsync(
                input.OrderCode,
                input.Phone,
                cancellationToken
            );

            if (order == null)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Pesanan tidak ditemukan. Pastikan nomor resi dan nomor HP sudah benar."
                );

                return View("Index", input);
            }

            return View("Detail", _presentation.CreateDetail(order));
        }
        catch (DbException ex)
        {
            _logger.LogError(
                ex,
                "Gagal mengambil data tracking pesanan."
            );

            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;

            ModelState.AddModelError(
                string.Empty,
                "Layanan tracking sedang tidak tersedia. Silakan coba beberapa saat lagi."
            );

            return View("Index", input);
        }
    }
}
