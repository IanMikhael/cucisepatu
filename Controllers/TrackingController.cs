using System.Data.Common;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MyKicksBuddy.Models.Tracking;
using MyKicksBuddy.Repositories;
using MyKicksBuddy.Services;

namespace MyKicksBuddy.Controllers;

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
    private readonly IWebHostEnvironment _environment;

    public TrackingController(
        TrackingRepository repository,
        TrackingPresentationService presentation,
        ILogger<TrackingController> logger,
        IWebHostEnvironment environment)
    {
        _repository = repository;
        _presentation = presentation;
        _logger = logger;
        _environment = environment;
    }

    [AllowAnonymous]
    [HttpGet("")]
    public IActionResult Index()
    {
        return View(new TrackingSearchModel());
    }

    [AllowAnonymous]
    [HttpPost("Detail")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("TrackingLookup")]
    public async Task<IActionResult> Detail(
        [FromForm] TrackingSearchModel input,
        CancellationToken cancellationToken)
    {
        // A new lookup replaces any previous customer grant; staff session is untouched.
        if (!ModelState.IsValid)
        {
            await HttpContext.SignOutAsync(CustomerTrackingSession.Scheme);
            return View("Index", input);
        }

        try
        {
            var grant = await _repository.FindLookupGrantAsync(
                input.OrderCode, input.Phone, cancellationToken);

            if (grant is null || grant.CustomerId == 0 || grant.OrderId == 0)
            {
                await HttpContext.SignOutAsync(CustomerTrackingSession.Scheme);
                ModelState.AddModelError(string.Empty,
                    "Pesanan tidak ditemukan. Pastikan nomor resi dan nomor HP sudah benar.");
                return View("Index", input);
            }

            var principal = CustomerTrackingSession.CreatePrincipal(grant.CustomerId, grant.OrderId);
            await HttpContext.SignInAsync(CustomerTrackingSession.Scheme, principal,
                new AuthenticationProperties
                {
                    IsPersistent = false,
                    AllowRefresh = false
                });

            // Post-redirect-get; the receipt and phone never appear in the URL.
            // Broader customer access is available only in local Development until reviewed.
            return RedirectToRoute(CustomerHomePresentation.FullPortalEnabled(_environment.EnvironmentName)
                ? "CustomerPortalHome" : "TrackingVerifiedDetail");
        }
        catch (DbException)
        {
            // Avoid attaching raw DB payloads/lookup inputs to application logs.
            _logger.LogWarning("Layanan database tracking tidak tersedia.");
            await HttpContext.SignOutAsync(CustomerTrackingSession.Scheme);
            return DatabaseUnavailable(input);
        }
    }

    [Authorize(Policy = CustomerTrackingSession.Policy)]
    [HttpGet("Detail", Name = "TrackingVerifiedDetail")]
    public async Task<IActionResult> DetailPage(CancellationToken cancellationToken)
    {
        if (!CustomerTrackingSession.TryRead(User, out var customerId, out var orderId))
        {
            await HttpContext.SignOutAsync(CustomerTrackingSession.Scheme);
            return RedirectToAction(nameof(Index));
        }

        try
        {
            // Re-check ownership and active account on every protected read.
            // Ignore IDs, order codes or phone values supplied by the browser.
            var order = await _repository.FindOwnedOrderAsync(customerId, orderId, cancellationToken);
            if (order is null)
            {
                await HttpContext.SignOutAsync(CustomerTrackingSession.Scheme);
                return RedirectToAction(nameof(Index));
            }

            ViewData["ReturnToCustomerHome"] = CustomerHomePresentation.FullPortalEnabled(_environment.EnvironmentName);
            return View("Detail", _presentation.CreateDetail(order));
        }
        catch (DbException)
        {
            _logger.LogWarning("Layanan database tracking tidak tersedia.");
            await HttpContext.SignOutAsync(CustomerTrackingSession.Scheme);
            return DatabaseUnavailable(new TrackingSearchModel());
        }
    }

    [Authorize(Policy = CustomerTrackingSession.Policy)]
    [HttpPost("Logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CustomerTrackingSession.Scheme);
        return RedirectToAction(nameof(Index));
    }

    private IActionResult DatabaseUnavailable(TrackingSearchModel input)
    {
        // The Index form uses the default (staff/anonymous) principal. On a protected
        // GET failure, avoid rendering a form with a customer-bound CSRF token.
        Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        if (CustomerTrackingSession.TryRead(User, out _, out _))
            return Content("Layanan tracking sedang tidak tersedia. Kembali ke halaman /Tracking dan coba lagi.",
                "text/plain; charset=utf-8");
        ModelState.AddModelError(string.Empty,
            "Layanan tracking sedang tidak tersedia. Silakan coba beberapa saat lagi.");
        return View("Index", input);
    }
}
