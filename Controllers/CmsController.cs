using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MyKicksBuddy.Services;

namespace MyKicksBuddy.Controllers;

[Authorize(Roles = "admin")]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class CmsController : Controller
{
    private readonly IWebHostEnvironment _environment;
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public CmsController(IWebHostEnvironment environment) => _environment = environment;
    private string FilePath => Path.Combine(_environment.ContentRootPath, "App_Data", "landing.json");

    [HttpGet]
    public IActionResult Index() => View();

    // The landing page reads only the published content.
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Content()
    {
        await Gate.WaitAsync();
        try
        {
            return System.IO.File.Exists(FilePath)
                ? base.Content(await System.IO.File.ReadAllTextAsync(FilePath), "application/json")
                : Json(new { });
        }
        finally { Gate.Release(); }
    }

    // Preview is an authenticated POST, not a publicly accessible browser-storage draft.
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(LandingContentValidator.MaxPayloadBytes)]
    [RequestFormLimits(ValueLengthLimit = LandingContentValidator.MaxPayloadBytes,
        MultipartBodyLengthLimit = LandingContentValidator.MaxPayloadBytes)]
    public IActionResult Preview([FromForm] string? payload)
    {
        if (!ModelState.IsValid || !LandingContentValidator.TryRead(payload ?? "", out var model, out var error))
            return BadRequest("Konten pratinjau tidak valid. Lengkapi data pada editor dan coba lagi.");

        ViewData["CmsPreviewJson"] = JsonSerializer.Serialize(model, LandingContentValidator.JsonOptions);
        return View("~/Views/Home/Index.cshtml");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(LandingContentValidator.MaxPayloadBytes)]
    public async Task<IActionResult> Publish([FromBody] JsonElement data)
    {
        if (!ModelState.IsValid || data.ValueKind != JsonValueKind.Object)
            return BadRequest(new { message = "Format konten tidak valid." });
        if (!LandingContentValidator.TryRead(data.GetRawText(), out var model, out var error))
            return BadRequest(new { message = error });

        await Gate.WaitAsync();
        try
        {
            model.PublishedAt = DateTimeOffset.UtcNow.ToString("O");
            model.PublishedBy = User.Identity?.Name ?? "Admin";
            var json = JsonSerializer.Serialize(model, LandingContentValidator.JsonOptions);
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var temp = FilePath + ".tmp";
            try
            {
                await System.IO.File.WriteAllTextAsync(temp, json);
                System.IO.File.Move(temp, FilePath, true);
            }
            finally
            {
                if (System.IO.File.Exists(temp)) System.IO.File.Delete(temp);
            }
            return base.Content(json, "application/json");
        }
        finally { Gate.Release(); }
    }
}
