using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MyKicksBuddy.Data;
using MyKicksBuddy.Models;

namespace MyKicksBuddy.Controllers;

[Authorize(Roles = "admin,kasir")]
public class DashboardController : Controller
{
    private readonly IDbConnectionFactory _db;

    public DashboardController(IDbConnectionFactory db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        using var conn = _db.CreateConnection();

        ViewBag.TodayRevenue = await conn.ExecuteScalarAsync<decimal>(
            "SELECT COALESCE(SUM(total), 0) FROM orders WHERE payment_status = 'lunas' AND DATE(created_at) = CURDATE()");
        ViewBag.TodayOrders = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM orders WHERE DATE(created_at) = CURDATE()");
        ViewBag.TodayPaidOrders = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM orders WHERE payment_status = 'lunas' AND DATE(created_at) = CURDATE()");
        ViewBag.TodayUnpaidOrders = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM orders WHERE payment_status = 'belum_bayar' AND DATE(created_at) = CURDATE()");

        ViewBag.OngoingOrders = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM orders WHERE status IN ('diterima', 'dicuci', 'siap_diambil')");
        ViewBag.CountDiterima = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM orders WHERE status = 'diterima'");
        ViewBag.CountDicuci = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM orders WHERE status = 'dicuci'");
        ViewBag.CountSiap = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM orders WHERE status = 'siap_diambil'");

        ViewBag.ActiveServices = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM services WHERE is_active = 1");
        ViewBag.InactiveServices = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM services WHERE is_active = 0");

        ViewBag.RevenueDays = (await conn.QueryAsync<(DateTime Day, decimal Amount)>(@"SELECT DATE(created_at) AS Day, COALESCE(SUM(total),0) AS Amount FROM orders WHERE payment_status='lunas' AND created_at >= CURDATE() - INTERVAL 6 DAY GROUP BY DATE(created_at)")).ToList();
        var topServices = await conn.QueryAsync<(string Name, int TotalTrx)>(
            @"SELECT s.name AS Name, COUNT(oi.id) AS TotalTrx
              FROM services s
              LEFT JOIN order_items oi ON oi.service_id = s.id AND oi.order_id IN (SELECT id FROM orders WHERE created_at >= CURDATE() - INTERVAL 6 DAY)
              GROUP BY s.id, s.name
              ORDER BY TotalTrx DESC
              LIMIT 3");
        ViewBag.TopServices = topServices.ToList();

        return View();
    }

    [Authorize(Roles = "admin")]
    public async Task<IActionResult> Services()
    {
        using var conn = _db.CreateConnection();
        var list = await conn.QueryAsync<ServiceModel>(
            @"SELECT id AS Id, name AS Name, description AS Description, price AS Price,
                     estimated_hours AS EstimatedHours, image_url AS ImageUrl, is_active AS IsActive
              FROM services
              ORDER BY id ASC");
        return View(list.ToList());
    }

    [Authorize(Roles = "admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleService(ulong id)
    {
        using var conn = _db.CreateConnection();
        await conn.ExecuteAsync(
            "UPDATE services SET is_active = IF(is_active = 1, 0, 1) WHERE id = @Id",
            new { Id = id });
        return RedirectToAction("Services");
    }

    [Authorize(Roles = "admin")]
    [HttpGet]
    public async Task<IActionResult> ServiceForm(ulong? id)
    {
        if (id is null) return View(new ServiceModel());
        using var conn = _db.CreateConnection();
        var service = await conn.QuerySingleOrDefaultAsync<ServiceModel>(@"SELECT id AS Id,name AS Name,description AS Description,price AS Price,estimated_hours AS EstimatedHours,image_url AS ImageUrl,is_active AS IsActive FROM services WHERE id=@id",new { id });
        return service is null ? NotFound() : View(service);
    }

    [Authorize(Roles = "admin")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ServiceForm(ServiceModel service)
    {
        if (string.IsNullOrWhiteSpace(service.Name) || service.Price < 0 || service.EstimatedHours < 1)
        {
            ModelState.AddModelError("", "Isi nama, harga, dan estimasi yang valid.");
            return View(service);
        }
        using var conn = _db.CreateConnection();
        if (service.Id == 0)
            await conn.ExecuteAsync("INSERT INTO services(name,description,price,estimated_hours,is_active) VALUES(@Name,@Description,@Price,@EstimatedHours,@IsActive)",service);
        else
            await conn.ExecuteAsync("UPDATE services SET name=@Name,description=@Description,price=@Price,estimated_hours=@EstimatedHours,is_active=@IsActive WHERE id=@Id",service);
        return RedirectToAction("Services");
    }
}
