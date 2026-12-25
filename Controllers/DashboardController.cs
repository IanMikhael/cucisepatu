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
        if (User.IsInRole("kasir"))
            return await CashierIndex();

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

    // K2: dashboard operasional kasir (read-only).
    private const string StaffOrderSelect = @"
        SELECT o.id AS Id, o.order_code AS OrderCode,
               COALESCE(c.full_name, '-') AS CustomerName,
               COALESCE(x.ServiceSummary, '-') AS ServiceSummary,
               o.status AS Status, o.payment_status AS PaymentStatus,
               o.total AS Total, o.created_at AS CreatedAt
        FROM orders o
        LEFT JOIN users c ON c.id = o.customer_id
        LEFT JOIN (
            SELECT a.order_id,
                   GROUP_CONCAT(CONCAT(a.service_name, ' x ', a.total_qty)
                       ORDER BY a.service_name SEPARATOR ', ') AS ServiceSummary
            FROM (
                SELECT oi.order_id, s.id AS service_id, s.name AS service_name,
                       SUM(oi.qty) AS total_qty
                FROM order_items oi
                JOIN services s ON s.id = oi.service_id
                GROUP BY oi.order_id, s.id, s.name
            ) a
            GROUP BY a.order_id
        ) x ON x.order_id = o.id";

    private const string ActiveOrderFilter =
        " WHERE o.status IN ('diterima', 'dicuci', 'siap_diambil') ";

    private async Task<IActionResult> CashierIndex()
    {
        using var conn = _db.CreateConnection();

        var model = new CashierDashboardViewModel
        {
            TodayTransactions = await conn.ExecuteScalarAsync<long>(
                "SELECT COUNT(*) FROM orders WHERE created_at >= CURDATE() AND created_at < CURDATE() + INTERVAL 1 DAY AND status <> 'dibatalkan'"),
            WashingOrders = await conn.ExecuteScalarAsync<long>(
                "SELECT COUNT(*) FROM orders WHERE status = 'dicuci'"),
            ReadyOrders = await conn.ExecuteScalarAsync<long>(
                "SELECT COUNT(*) FROM orders WHERE status = 'siap_diambil'"),
            UnpaidOrders = await conn.ExecuteScalarAsync<long>(
                "SELECT COUNT(*) FROM orders WHERE payment_status = 'belum_bayar' AND status IN ('diterima','dicuci','siap_diambil')"),
            Orders = (await conn.QueryAsync<CashierOrderRow>(
                StaffOrderSelect + ActiveOrderFilter +
                " ORDER BY o.created_at DESC, o.id DESC LIMIT 4")).ToList()
        };

        return View("Cashier", model);
    }

    // Read-only navigation for K2; write actions belong to the order-management module.
    [HttpGet]
    public async Task<IActionResult> OrderQueue(int page = 1)
    {
        const int pageSize = 25;
        page = Math.Clamp(page, 1, 100000);
        using var conn = _db.CreateConnection();
        var items = (await conn.QueryAsync<CashierOrderRow>(
            StaffOrderSelect + " ORDER BY o.created_at DESC, o.id DESC LIMIT @Take OFFSET @Skip",
            new { Take = pageSize + 1, Skip = (page - 1) * pageSize })).ToList();

        return View(new StaffOrderQueueViewModel
        {
            Orders = items.Take(pageSize).ToList(),
            Page = page,
            HasNext = items.Count > pageSize
        });
    }

    [HttpGet]
    public async Task<IActionResult> OrderDetail(ulong id)
    {
        using var conn = _db.CreateConnection();
        var row = await conn.QuerySingleOrDefaultAsync<CashierOrderRow>(
            StaffOrderSelect + " WHERE o.id = @Id",
            new { Id = id });

        return row is null ? NotFound() : View(row);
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
    public async Task<IActionResult> ServiceForm(
        ServiceModel service,
        IFormFile? imageFile,
        [FromServices] IWebHostEnvironment environment)
    {
        using var conn = _db.CreateConnection();

        service.ImageUrl = null;

        if (service.Id != 0)
        {
            var existing = await conn.QuerySingleOrDefaultAsync<ServiceModel>(
                "SELECT id AS Id, image_url AS ImageUrl FROM services WHERE id=@Id",
                new { service.Id });

            if (existing is null)
                return NotFound();

            service.ImageUrl = existing.ImageUrl;
        }

        if (string.IsNullOrWhiteSpace(service.Name) ||
            service.Name.Length > 100 ||
            (service.Description?.Length ?? 0) > 255 ||
            service.Price < 0 ||
            service.EstimatedHours < 1)
        {
            ModelState.AddModelError("", "Isi data layanan dengan benar.");
        }

        byte[]? imageBytes = null;
        string? extension = null;

        if (imageFile != null)
        {
            if (imageFile.Length < 12 ||
                imageFile.Length > 2 * 1024 * 1024)
            {
                ModelState.AddModelError(
                    "", "Ukuran gambar tidak valid. Maksimal 2 MB.");
            }
            else
            {
                using var buffer = new MemoryStream();
                await imageFile.CopyToAsync(buffer);
                imageBytes = buffer.ToArray();

                if (imageBytes[0] == 0xFF &&
                    imageBytes[1] == 0xD8 &&
                    imageBytes[2] == 0xFF)
                    extension = ".jpg";
                else if (imageBytes[0] == 0x89 &&
                         imageBytes[1] == 0x50 &&
                         imageBytes[2] == 0x4E &&
                         imageBytes[3] == 0x47 &&
                         imageBytes[4] == 0x0D &&
                         imageBytes[5] == 0x0A &&
                         imageBytes[6] == 0x1A &&
                         imageBytes[7] == 0x0A)
                    extension = ".png";
                else if (
                    System.Text.Encoding.ASCII.GetString(imageBytes, 0, 4) == "RIFF" &&
                    System.Text.Encoding.ASCII.GetString(imageBytes, 8, 4) == "WEBP")
                    extension = ".webp";
                else
                    ModelState.AddModelError(
                        "", "Gunakan gambar JPG, PNG, atau WebP.");
            }
        }

        if (!ModelState.IsValid)
            return View(service);

        string? uploadedPath = null;

        if (imageBytes != null && extension != null)
        {
            var directory = Path.Combine(
                environment.WebRootPath, "uploads", "services");

            Directory.CreateDirectory(directory);

            var fileName = Guid.NewGuid().ToString("N") + extension;
            uploadedPath = Path.Combine(directory, fileName);

            await System.IO.File.WriteAllBytesAsync(
                uploadedPath, imageBytes);

            service.ImageUrl = "/uploads/services/" + fileName;
        }

        try
        {
            if (service.Id == 0)
            {
                await conn.ExecuteAsync(
                    @"INSERT INTO services
                      (name, description, price, estimated_hours,
                       estimated_duration_days, image_url, is_active)
                      VALUES (@Name, @Description, @Price, @EstimatedHours,
                       CEIL(@EstimatedHours / 24.0), @ImageUrl, @IsActive)",
                    service);
            }
            else
            {
                await conn.ExecuteAsync(
                    @"UPDATE services SET
                      name=@Name,
                      description=@Description,
                      price=@Price,
                      estimated_hours=@EstimatedHours,
                      estimated_duration_days=CEIL(@EstimatedHours / 24.0),
                      image_url=@ImageUrl,
                      is_active=@IsActive
                      WHERE id=@Id",
                    service);
            }
        }
        catch
        {
            if (uploadedPath != null)
                System.IO.File.Delete(uploadedPath);

            throw;
        }

        return RedirectToAction("Services");
    }
}
