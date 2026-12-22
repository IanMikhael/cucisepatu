using System.Data.Common;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MyKicksBuddy.Repositories;
using MyKicksBuddy.Models.Tracking;
using MyKicksBuddy.Services;

namespace MyKicksBuddy.Controllers;

[Authorize(Policy = CustomerTrackingSession.Policy)]
[Route("Customer")]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class CustomerController : Controller
{
    private readonly CustomerPortalRepository _portal;
    private readonly TrackingRepository _tracking;
    private readonly TrackingPresentationService _presentation;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<CustomerController> _logger;

    public CustomerController(CustomerPortalRepository portal, TrackingRepository tracking,
        TrackingPresentationService presentation, IWebHostEnvironment environment,
        ILogger<CustomerController> logger)
    {
        _portal = portal;
        _tracking = tracking;
        _presentation = presentation;
        _environment = environment;
        _logger = logger;
    }

    [HttpGet("", Name = "CustomerPortalHome")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        if (!CustomerHomePresentation.FullPortalEnabled(_environment.EnvironmentName)) return NotFound();
        if (!CustomerTrackingSession.TryRead(User, out var customerId, out var grantOrderId))
            return await InvalidGrant();
        try
        {
            var home = await _portal.GetHomeAsync(customerId, grantOrderId, cancellationToken);
            if (home is null) return await InvalidGrant();
            ViewData["PortalCustomerName"] = home.FullName;
            return View(home);
        }
        catch (DbException) { return Unavailable(); }
    }

    [HttpGet("History", Name = "CustomerPortalHistory")]
    public async Task<IActionResult> History(string? status, int page = 1,
        CancellationToken cancellationToken = default)
    {
        if (!CustomerHomePresentation.FullPortalEnabled(_environment.EnvironmentName)) return NotFound();
        if (!CustomerTrackingSession.TryRead(User, out var customerId, out var grantOrderId))
            return await InvalidGrant();
        try
        {
            var filter = CustomerHistoryPresentation.ParseFilter(status);
            var history = await _portal.GetHistoryAsync(customerId, grantOrderId, filter, page, cancellationToken);
            if (history is null) return await InvalidGrant();
            ViewData["PortalCustomerName"] = history.FullName;
            ViewData["PortalHistory"] = true;
            return View(history);
        }
        catch (DbException) { return Unavailable(); }
    }

    [HttpGet("Order/{id}", Name = "CustomerPortalOrder")]
    public async Task<IActionResult> Order(ulong id, CancellationToken cancellationToken)
    {
        if (!CustomerHomePresentation.FullPortalEnabled(_environment.EnvironmentName)) return NotFound();
        if (!CustomerTrackingSession.TryRead(User, out var customerId, out var grantOrderId))
            return await InvalidGrant();
        try
        {
            if (!await _portal.HasValidGrantAsync(customerId, grantOrderId, cancellationToken))
                return await InvalidGrant();
            var order = await _tracking.FindOwnedOrderAsync(customerId, id, cancellationToken);
            if (order is null) return NotFound();
            ViewData["ReturnToCustomerHome"] = true;
            return View("~/Views/Tracking/Detail.cshtml", _presentation.CreateDetail(order));
        }
        catch (DbException) { return Unavailable(); }
    }

    [HttpGet("Order/{id}/Receipt", Name = "CustomerPortalReceipt")]
    public Task<IActionResult> Receipt(ulong id, CancellationToken cancellationToken) =>
        ReceiptCore(id, false, cancellationToken);

    [HttpGet("Order/{id}/Receipt/Pdf", Name = "CustomerPortalReceiptPdf")]
    public Task<IActionResult> ReceiptPdf(ulong id, CancellationToken cancellationToken) =>
        ReceiptCore(id, true, cancellationToken);

    // Both HTML and PDF always re-read the owned order from the database.
    // This helper is not an action, and client query/form arguments cannot set
    // the customer ID, the receipt data, or the payment state.
    private async Task<IActionResult> ReceiptCore(ulong id, bool download,
        CancellationToken cancellationToken)
    {
        if (!CustomerHomePresentation.FullPortalEnabled(_environment.EnvironmentName)) return NotFound();
        if (!CustomerTrackingSession.TryRead(User, out var customerId, out var grantOrderId))
            return await InvalidGrant();
        if (id == 0) return NotFound();
        try
        {
            if (!await _portal.HasValidGrantAsync(customerId, grantOrderId, cancellationToken))
                return await InvalidGrant();
            var order = await _tracking.FindOwnedOrderAsync(customerId, id, cancellationToken);
            if (order is null || order.OrderId != id) return NotFound();

            var receipt = CustomerReceiptPresentation.Create(order);
            if (!download)
            {
                ViewData["PortalCustomerName"] = receipt.Detail.CustomerName ?? "Pelanggan";
                ViewData["PortalReceiptOrderId"] = order.OrderId;
                return View("Receipt", receipt);
            }

            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var bytes = CustomerReceiptPdf.Create(receipt);
                Response.Headers["Cache-Control"] = "no-store, private";
                Response.Headers["X-Content-Type-Options"] = "nosniff";
                return File(bytes, "application/pdf", CustomerReceiptPresentation.FileName(receipt));
            }
            catch (Exception error)
            {
                // Do not expose raw receipt data, PII or internal PDF errors.
                _logger.LogError("Pembuatan PDF resi gagal ({ErrorType}).", error.GetType().Name);
                return StatusCode(500, "Resi PDF belum dapat dibuat. Silakan coba beberapa saat lagi.");
            }
        }
        catch (DbException) { return Unavailable(); }
    }

    private async Task<IActionResult> InvalidGrant()
    {
        await HttpContext.SignOutAsync(CustomerTrackingSession.Scheme);
        return RedirectToAction("Index", "Tracking");
    }

    private IActionResult Unavailable()
    {
        _logger.LogWarning("Layanan database beranda pelanggan tidak tersedia.");
        return StatusCode(503, "Layanan pelanggan sedang tidak tersedia. Silakan coba beberapa saat lagi.");
    }
}
