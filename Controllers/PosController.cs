using System.Security.Claims;
using System.Text.Json;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MyKicksBuddy.Data;
using MyKicksBuddy.Models;

namespace MyKicksBuddy.Controllers;

[Authorize(Roles = "admin,kasir")]
public class PosController : Controller
{
    private readonly IDbConnectionFactory _db;

    public PosController(IDbConnectionFactory db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        using var conn = _db.CreateConnection();
        var services = await conn.QueryAsync<ServiceModel>(
            @"SELECT id AS Id, name AS Name, description AS Description, price AS Price,
                     estimated_hours AS EstimatedHours, estimated_duration_days AS EstimatedDurationDays,
                     image_url AS ImageUrl, is_active AS IsActive
              FROM services
              WHERE is_active = 1
              ORDER BY id ASC");

        ViewBag.Services = services.ToList();
        return View();
    }

    [HttpGet]
    public async Task<IActionResult> SearchCustomer(string q)
    {
        if (string.IsNullOrWhiteSpace(q))
            return Json(Array.Empty<object>());

        using var conn = _db.CreateConnection();
        var list = await conn.QueryAsync(
            @"SELECT id AS Id, full_name AS FullName, phone AS Phone
              FROM users
              WHERE role = 'customer'
                AND (phone LIKE @Query OR full_name LIKE @Query)
              LIMIT 5",
            new { Query = $"%{q.Trim()}%" });

        return Json(list);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QuickAddCustomer(
        [FromForm] string fullName,
        [FromForm] string phone,
        [FromForm] string? email)
    {
        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(phone))
            return BadRequest(new { message = "Nama dan No. HP wajib diisi." });

        var cleanPhone = phone.Trim();
        using var conn = _db.CreateConnection();

        var existing = await conn.QueryFirstOrDefaultAsync(
            @"SELECT id AS Id, full_name AS FullName, phone AS Phone, created_at AS CreatedAt
              FROM users
              WHERE role = 'customer' AND phone = @Phone
              LIMIT 1",
            new { Phone = cleanPhone });

        if (existing != null)
        {
            string createdLabel = "";
            if (existing.CreatedAt is DateTime dt)
                createdLabel = dt.ToString("d MMM yyyy", new System.Globalization.CultureInfo("id-ID"));

            return Conflict(new
            {
                duplicate = true,
                existing = new
                {
                    id = existing.Id,
                    fullName = existing.FullName,
                    phone = existing.Phone,
                    createdAt = createdLabel
                }
            });
        }

        var id = await conn.ExecuteScalarAsync<ulong>(
            @"INSERT INTO users (role, full_name, phone, email, is_active)
              VALUES ('customer', @FullName, @Phone, @Email, 1);
              SELECT LAST_INSERT_ID();",
            new
            {
                FullName = fullName.Trim(),
                Phone = cleanPhone,
                Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim()
            });

        return Json(new { id, fullName = fullName.Trim(), phone = cleanPhone });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Store(
        ulong customerId,
        string paymentMethod,
        string paymentAction,
        decimal? amountReceived,
        string shoesJson)
    {
        if (customerId == 0)
        {
            TempData["Error"] = "Pelanggan belum dipilih.";
            return RedirectToAction("Index");
        }
        if (string.IsNullOrWhiteSpace(shoesJson))
        {
            TempData["Error"] = "Data layanan kosong.";
            return RedirectToAction("Index");
        }

        var jsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var shoes = JsonSerializer.Deserialize<List<PosShoeInput>>(shoesJson, jsonOpts) ?? new List<PosShoeInput>();
        var validShoes = shoes.Where(s => s.Services != null && s.Services.Any()).ToList();

        if (!validShoes.Any())
        {
            TempData["Error"] = "Pilih minimal 1 layanan pada salah satu sepatu.";
            return RedirectToAction("Index");
        }

        var handlerId = ulong.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "1");
        decimal total = validShoes.Sum(s => s.Services.Sum(l => l.Price));
        string orderCode = "MKB-" + DateTime.Now.ToString("yyMMddHHmmss");
        bool isPaid = paymentAction != "belum_bayar";
        string paymentStatus = isPaid ? "lunas" : "belum_bayar";
        DateTime? paymentExpiresAt = isPaid ? null : DateTime.Now.AddMinutes(15);
        string method = paymentMethod == "qris_toko" ? "qris_toko" : "tunai";
        decimal received = (isPaid && method == "tunai") ? (amountReceived ?? total) : (isPaid ? total : 0);
        decimal change = (isPaid && method == "tunai") ? Math.Max(0, received - total) : 0;

        string orderNotes = string.Join(" | ", validShoes.Select((s, i) =>
            $"Sepatu {i + 1}: {(string.IsNullOrWhiteSpace(s.Description) ? "-" : s.Description)}"));

        using var conn = _db.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();

        try
        {
            var orderId = await conn.ExecuteScalarAsync<ulong>(
                @"INSERT INTO orders (order_code, customer_id, handled_by, subtotal, total, status, payment_status, payment_expires_at, notes)
                  VALUES (@OrderCode, @CustomerId, @HandledBy, @Total, @Total, 'diterima', @PaymentStatus, @PaymentExpiresAt, @Notes);
                  SELECT LAST_INSERT_ID();",
                new
                {
                    OrderCode = orderCode,
                    CustomerId = customerId,
                    HandledBy = handlerId,
                    Total = total,
                    PaymentStatus = paymentStatus,
                    PaymentExpiresAt = paymentExpiresAt,
                    Notes = orderNotes
                }, tx);

            foreach (var shoe in validShoes)
            {
                var desc = string.IsNullOrWhiteSpace(shoe.Description) ? "-" : shoe.Description;
                foreach (var svc in shoe.Services)
                {
                    await conn.ExecuteAsync(
                        @"INSERT INTO order_items (order_id, service_id, shoe_description, qty, price, subtotal)
                          VALUES (@OrderId, @ServiceId, @ShoeDescription, 1, @Price, @Subtotal)",
                        new
                        {
                            OrderId = orderId,
                            ServiceId = svc.ServiceId,
                            ShoeDescription = desc,
                            Price = svc.Price,
                            Subtotal = svc.Price
                        }, tx);
                }
            }

            if (isPaid)
            {
                await conn.ExecuteAsync(
                    @"INSERT INTO payments (order_id, gross_amount, method, status, amount_received, change_amount, confirmed_by, paid_at)
                      VALUES (@OrderId, @Total, @Method, 'lunas', @Received, @Change, @ConfirmedBy, NOW())",
                    new
                    {
                        OrderId = orderId,
                        Total = total,
                        Method = method,
                        Received = received,
                        Change = change,
                        ConfirmedBy = handlerId
                    }, tx);
            }

            await conn.ExecuteAsync(
                @"INSERT INTO order_status_log (order_id, status, note, changed_by)
                  VALUES (@OrderId, 'diterima', @Note, @ChangedBy)",
                new
                {
                    OrderId = orderId,
                    Note = isPaid ? "Pesanan diterima & pembayaran dikonfirmasi Lunas di kasir" : "Pesanan diterima (Belum Bayar - batas waktu 15 menit)",
                    ChangedBy = handlerId
                }, tx);

            tx.Commit();
            return RedirectToAction("Receipt", new { id = orderId });
        }
        catch (Exception ex)
        {
            tx.Rollback();
            TempData["Error"] = "Gagal menyimpan transaksi: " + ex.Message;
            return RedirectToAction("Index");
        }
    }

    [HttpGet]
    public async Task<IActionResult> Receipt(ulong id)
    {
        using var conn = _db.CreateConnection();

        // Auto-expire pesanan belum_bayar yang sudah melewati batas waktu 15 menit
        await conn.ExecuteAsync(
            @"UPDATE orders
              SET payment_status = 'expired',
                  status = 'dibatalkan'
              WHERE id = @Id
                AND payment_status = 'belum_bayar'
                AND payment_expires_at IS NOT NULL
                AND payment_expires_at <= NOW()",
            new { Id = id });

        var order = await conn.QueryFirstOrDefaultAsync(
            @"SELECT o.id AS Id, o.order_code AS OrderCode, o.total AS Total,
                     o.status AS Status, o.payment_status AS PaymentStatus,
                     o.payment_expires_at AS PaymentExpiresAt,
                     o.notes AS Notes, o.created_at AS CreatedAt,
                     c.full_name AS CustomerName, c.phone AS CustomerPhone,
                     h.full_name AS HandlerName,
                     p.method AS PaymentMethod, p.amount_received AS AmountReceived,
                     p.change_amount AS ChangeAmount
              FROM orders o
              JOIN users c ON c.id = o.customer_id
              LEFT JOIN users h ON h.id = o.handled_by
              LEFT JOIN payments p ON p.order_id = o.id
              WHERE o.id = @Id
              LIMIT 1",
            new { Id = id });

        if (order == null)
            return NotFound("Transaksi tidak ditemukan.");

        var items = await conn.QueryAsync(
            @"SELECT oi.qty AS Qty, oi.price AS Price, oi.subtotal AS Subtotal,
                     oi.shoe_description AS ShoeDescription,
                     s.name AS ServiceName, s.estimated_hours AS EstimatedHours,
                     s.estimated_duration_days AS EstimatedDurationDays
              FROM order_items oi
              JOIN services s ON s.id = oi.service_id
              WHERE oi.order_id = @Id
              ORDER BY oi.id ASC",
            new { Id = id });

        ViewBag.Order = order;
        ViewBag.Items = items.ToList();
        return View();
    }

    public class PosShoeInput
    {
        public string? Description { get; set; }
        public List<PosServiceItem> Services { get; set; } = new();
    }

    public class PosServiceItem
    {
        public ulong ServiceId { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
    }
}
