using System.Data.Common;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MyKicksBuddy.Data;
using MyKicksBuddy.Models;
using MyKicksBuddy.Services;

namespace MyKicksBuddy.Controllers;

public class HomeController : Controller
{
    private readonly ILogger<HomeController> _logger;

    public HomeController(ILogger<HomeController> logger) => _logger = logger;

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Index() => View();

    // Use the same data source as Kelola Layanan and POS. Do not substitute demo prices.
    [AllowAnonymous]
    [HttpGet]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Services([FromServices] IDbConnectionFactory factory)
    {
        try
        {
            using var connection = factory.CreateConnection();
            var services = await connection.QueryAsync<ServiceModel>(@"
                SELECT id AS Id, name AS Name, description AS Description, price AS Price,
                       estimated_hours AS EstimatedHours, estimated_duration_days AS EstimatedDurationDays,
                       image_url AS ImageUrl
                FROM services WHERE is_active = 1 ORDER BY id");

            return Json(services.Select(service => new
            {
                name = service.Name,
                description = service.Description ?? "",
                price = service.Price,
                // Preserve the existing days field for compatibility.
                days = service.EstimatedDurationDays ?? Math.Max(1, (int)Math.Ceiling(service.EstimatedHours / 24.0)),
                estimatedHours = service.EstimatedHours,
                estimateLabel = ServiceDurationPresentation.Format(service.EstimatedHours, service.EstimatedDurationDays),
                imageUrl = SafeImageUrl(service.ImageUrl)
            }).ToList());
        }
        catch (DbException)
        {
            _logger.LogWarning("Katalog layanan publik tidak dapat diakses.");
            return StatusCode(503, new { message = "Daftar layanan belum dapat dimuat." });
        }
    }

    private static string? SafeImageUrl(string? path)
    {
        // Files uploaded by Owner are stored under /uploads/services; also support local
        // legacy image assets. Do not return arbitrary external URLs or file paths.
        if (string.IsNullOrWhiteSpace(path)) return null;
        return Regex.IsMatch(path, @"\A/(?:uploads/services|images)/[a-zA-Z0-9_-]+\.(?:jpe?g|png|webp)\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) ? path : null;
    }

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
