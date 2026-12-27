using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MyKicksBuddy.Data;
using MyKicksBuddy.Models;
using MyKicksBuddy.Services;

namespace MyKicksBuddy.Controllers;

[Authorize(Roles = "admin")]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class ReportsController : Controller
{
    private readonly TransactionReportData _data;
    private readonly IWebHostEnvironment _environment;
    public ReportsController(IDbConnectionFactory db, IWebHostEnvironment environment)
    { _data = new TransactionReportData(db); _environment = environment; }

    [HttpGet]
    public async Task<IActionResult> Index(DateTime? from, DateTime? to, string? period)
    {
        if (!TryRange(from, to, period, out var start, out var end, out var mode))
            return BadRequest("Rentang tanggal tidak valid. Pilih maksimal 366 hari.");
        return View(await _data.LoadAsync(start, end, mode, User.Identity?.Name ?? "Admin"));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Export(DateTime? from, DateTime? to, string? format, string[]? sections)
    {
        if (!from.HasValue || !to.HasValue ||
            !TryRange(from, to, "custom", out var start, out var end, out _) ||
            format is not ("pdf" or "xlsx") || sections is null || sections.Length == 0 ||
            sections.Any(x => !TransactionReportModel.AllowedSections.Contains(x)))
            return BadRequest("Pilih format dan minimal satu bagian laporan dengan periode yang valid.");

        var selected = sections.ToHashSet(StringComparer.Ordinal);
        var report = await _data.LoadAsync(start, end, "custom", User.Identity?.Name ?? "Admin");
        var name = $"laporan-transaksi-{start:yyyyMMdd}-{end:yyyyMMdd}";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        if (format == "pdf")
            return File(TransactionReportPdf.Create(report, selected, _environment.IsDevelopment()), "application/pdf", name + ".pdf");
        return File(TransactionReportExcel.Create(report, selected),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", name + ".xlsx");
    }

    // Preserve the legacy CSV URL, using the same paid-date rule.
    [HttpGet]
    public async Task<IActionResult> ExportCsv(DateTime? from, DateTime? to)
    {
        if (!TryRange(from, to, "weekly", out var start, out var end, out var mode))
            return BadRequest("Rentang tanggal tidak valid.");
        var report = await _data.LoadAsync(start, end, mode, User.Identity?.Name ?? "Admin");
        var csv = new StringBuilder("Tanggal Pelunasan;Nomor Resi;Pendapatan (Rp)\r\n");
        foreach (var row in report.Orders.Where(x => x.IsPaid))
        {
            var code = row.OrderCode;
            if (code.Length > 0 && "=+-@\t\r\n".Contains(code[0])) code = "'" + code;
            csv.Append(row.PaidAt?.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)).Append(';')
                .Append('"').Append(code.Replace("\"", "\"\"")).Append('"').Append(';')
                .Append(row.Total.ToString("0.00", CultureInfo.InvariantCulture)).Append("\r\n");
        }
        return File(new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray(),
            "text/csv", $"laporan-transaksi-{start:yyyyMMdd}-{end:yyyyMMdd}.csv");
    }

    private bool TryRange(DateTime? from, DateTime? to, string? period,
        out DateTime start, out DateTime end, out string mode)
    {
        start = end = DateTime.Today;
        mode = period ?? "weekly";
        if (!ModelState.IsValid || mode is not ("daily" or "weekly" or "monthly" or "custom")) return false;
        if (from.HasValue || to.HasValue)
        {
            if (!from.HasValue || !to.HasValue) return false;
            start = from.Value.Date;
            end = to.Value.Date;
            mode = "custom";
        }
        else
        {
            if (mode == "custom") return false;
            start = mode switch
            {
                "daily" => end, "monthly" => new DateTime(end.Year, end.Month, 1), _ => end.AddDays(-6)
            };
        }
        return start >= new DateTime(2000, 1, 1) && end < DateTime.MaxValue.Date &&
            start <= end && (end - start).Days < 366;
    }
}
