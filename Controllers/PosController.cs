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
    private static readonly SemaphoreSlim CustomerRegistrationGate = new(1, 1);

    private static string NormalizePhone(string phone) =>
        phone.Trim().Replace(" ", "").Replace("-", "");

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
        if (string.IsNullOrWhiteSpace(q) || q.Trim().Length < 2 || q.Length > 150)
            return Json(Array.Empty<object>());

        using var conn = _db.CreateConnection();
        var list = await conn.QueryAsync(
            @"SELECT id AS Id, full_name AS FullName, phone AS Phone
              FROM users
              WHERE role = 'customer' AND is_active = 1
                AND (phone LIKE @Query OR full_name LIKE @Query
                     OR REPLACE(REPLACE(phone, ' ', ''), '-', '') LIKE @PhoneQuery)
              LIMIT 5",
            new { Query = $"%{q.Trim()}%",
                PhoneQuery = NormalizePhone(q).Any(char.IsDigit) ? $"%{NormalizePhone(q)}%" : null });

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

        var cleanPhone = NormalizePhone(phone);
        var cleanEmail = string.IsNullOrWhiteSpace(email) ? null : email.Trim();

        if (fullName.Trim().Length > 150 || phone.Trim().Length > 20 ||
            cleanPhone.Length > 20 ||
            !System.Text.RegularExpressions.Regex.IsMatch(cleanPhone, @"^\+?[0-9]{6,20}$"))
            return BadRequest(new { message = "Nama atau nomor HP tidak valid." });

        if (cleanEmail != null &&
            (cleanEmail.Length > 150 ||
             !System.Net.Mail.MailAddress.TryCreate(cleanEmail, out var parsedEmail) ||
             !string.Equals(parsedEmail.Address, cleanEmail, StringComparison.OrdinalIgnoreCase)))
            return BadRequest(new { message = "Format email tidak valid." });

        // Serializes the lookup and registration in this application instance.
        await CustomerRegistrationGate.WaitAsync(HttpContext.RequestAborted);
        try
        {
            using var conn = _db.CreateConnection();

            var existing = await conn.QueryFirstOrDefaultAsync(
                @"SELECT id AS Id, full_name AS FullName, phone AS Phone,
                         created_at AS CreatedAt, is_active AS IsActive
                  FROM users
                  WHERE role = 'customer'
                    AND REPLACE(REPLACE(phone, ' ', ''), '-', '') = @Phone
                  ORDER BY id LIMIT 1",
                new { Phone = cleanPhone });

            if (existing != null)
            {
                if (!Convert.ToBoolean(existing.IsActive))
                    return Conflict(new { message = "Pelanggan sudah terdaftar tetapi tidak aktif." });

                string createdLabel = existing.CreatedAt is DateTime dt
                    ? dt.ToString("d MMM yyyy", new System.Globalization.CultureInfo("id-ID"))
                    : "";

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

            if (cleanEmail != null &&
                await conn.ExecuteScalarAsync<long>(
                    "SELECT COUNT(*) FROM users WHERE email = @Email",
                    new { Email = cleanEmail }) > 0)
                return Conflict(new { message = "Email sudah terdaftar. Gunakan email lain atau kosongkan." });

            try
            {
                var id = await conn.ExecuteScalarAsync<ulong>(
                    @"INSERT INTO users (role, full_name, phone, email, is_active)
                      VALUES ('customer', @FullName, @Phone, @Email, 1);
                      SELECT LAST_INSERT_ID();",
                    new { FullName = fullName.Trim(), Phone = cleanPhone, Email = cleanEmail });

                return Json(new { id, fullName = fullName.Trim(), phone = cleanPhone });
            }
            catch (MySqlConnector.MySqlException ex) when (ex.Number == 1062)
            {
                return Conflict(new { message = "Data pelanggan sudah terdaftar. Periksa nomor HP atau email." });
            }
        }
        finally
        {
            CustomerRegistrationGate.Release();
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Store(
        ulong customerId,
        string paymentMethod,
        string paymentAction,
        decimal? amountReceived,
        string? itemsJson,
        string? shoeDescription,
        bool qrisConfirmed = false,
        long? qrisQuotedCents = null)
    {
        IActionResult Fail(string message)
        {
            TempData["Error"] = message;
            return RedirectToAction(nameof(Index));
        }

        if (!ModelState.IsValid || customerId == 0)
            return Fail("Data transaksi tidak valid atau pelanggan belum dipilih.");

        if (!ulong.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var handlerId)
            || handlerId == 0)
            return Forbid();

        if (paymentMethod != "tunai" && paymentMethod != "qris_toko")
            return Fail("Pilih metode pembayaran yang valid.");

        if (paymentAction != "lunas" && paymentAction != "belum_bayar")
            return Fail("Pilih tindakan pembayaran yang valid.");

        var description = (shoeDescription ?? "").Trim();
        if (description.Length > 255)
            return Fail("Keterangan sepatu maksimal 255 karakter.");

        if (string.IsNullOrWhiteSpace(itemsJson) || itemsJson.Length > 20000)
            return Fail("Pilih minimal satu layanan.");

        List<PosLineInput?>? input;
        try
        {
            input = JsonSerializer.Deserialize<List<PosLineInput?>>(itemsJson,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString
                });
        }
        catch (JsonException)
        {
            return Fail("Data layanan tidak valid.");
        }

        if (input is null || input.Count == 0 || input.Count > 100 ||
            input.Any(x => x is null || x.ServiceId == 0 || x.Quantity < 1 || x.Quantity > 99))
            return Fail("Pilih layanan dengan kuantitas 1 sampai 99.");

        var lines = input.Select(x => x!).ToList();
        if (lines.Select(x => x.ServiceId).Distinct().Count() != lines.Count)
            return Fail("Layanan duplikat tidak valid.");

        var isPaid = paymentAction == "lunas";
        if (isPaid && paymentMethod == "qris_toko" &&
            (!qrisConfirmed || qrisQuotedCents is null || qrisQuotedCents.Value < 0))
            return Fail("Konfirmasi nominal dan dana QRIS yang diterima toko terlebih dahulu.");

        using var conn = _db.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();

        try
        {
            var activeCustomer = await conn.QueryFirstOrDefaultAsync<ulong?>(
                @"SELECT id FROM users
                  WHERE id=@Id AND role='customer' AND is_active=1 FOR UPDATE",
                new { Id = customerId }, tx);

            if (activeCustomer is null)
                return Fail("Pelanggan tidak tersedia atau tidak aktif.");

            var services = (await conn.QueryAsync<ServiceModel>(
                @"SELECT id AS Id, price AS Price FROM services
                  WHERE id IN @Ids AND is_active=1 FOR UPDATE",
                new { Ids = lines.Select(x => x.ServiceId).ToArray() }, tx))
                .ToDictionary(x => x.Id);

            if (services.Count != lines.Count || services.Values.Any(s => s.Price < 0))
                return Fail("Ada layanan yang tidak aktif atau tidak tersedia. Pilih ulang layanan.");

            // Prices are read from the database, never from the submitted payload.
            var total = lines.Sum(x => services[x.ServiceId].Price * x.Quantity);
            const decimal maxAmount = 9999999999.99m;
            if (total > maxAmount)
                return Fail("Total transaksi melebihi batas yang didukung.");

            // Do not mark QRIS as paid when the confirmed display total no longer
            // matches the current authoritative service prices.
            if (isPaid && paymentMethod == "qris_toko" &&
                total * 100m != qrisQuotedCents!.Value)
                return Fail("Total layanan berubah. Jangan bayar ulang; periksa dana QRIS yang sudah diterima bersama petugas toko.");

            decimal? received = null;
            decimal? change = null;
            if (isPaid && paymentMethod == "tunai")
            {
                if (amountReceived is null || amountReceived.Value < total ||
                    amountReceived.Value > maxAmount ||
                    decimal.Round(amountReceived.Value, 2) != amountReceived.Value)
                    return Fail("Uang diterima harus valid dan minimal sebesar total transaksi.");

                received = amountReceived.Value;
                change = received.Value - total;
            }
            else if (isPaid)
            {
                received = total;
                change = 0m;
            }

            var orderCode = "MKB-" + DateTime.Now.ToString("yyMMddHHmmss") +
                "-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
            var paymentStatus = isPaid ? "lunas" : "belum_bayar";

            var orderId = await conn.ExecuteScalarAsync<ulong>(
                @"INSERT INTO orders
                  (order_code, customer_id, handled_by, subtotal, total, status,
                   payment_status, payment_expires_at, notes)
                  VALUES (@OrderCode, @CustomerId, @HandledBy, @Total, @Total,
                         'diterima', @PaymentStatus, NULL, @Notes);
                  SELECT LAST_INSERT_ID();",
                new { OrderCode = orderCode, CustomerId = customerId,
                      HandledBy = handlerId, Total = total, PaymentStatus = paymentStatus,
                      Notes = description }, tx);

            foreach (var line in lines)
            {
                var price = services[line.ServiceId].Price;
                await conn.ExecuteAsync(
                    @"INSERT INTO order_items
                      (order_id, service_id, shoe_description, qty, price, subtotal)
                      VALUES (@OrderId, @ServiceId, @Description, @Qty, @Price, @Subtotal)",
                    new { OrderId = orderId, line.ServiceId,
                          Description = description.Length == 0 ? "-" : description,
                          Qty = line.Quantity, Price = price,
                          Subtotal = price * line.Quantity }, tx);
            }

            // Record the chosen method for unpaid as well as paid transactions.
            await conn.ExecuteAsync(
                @"INSERT INTO payments
                  (order_id, gross_amount, method, status, amount_received,
                   change_amount, confirmed_by, paid_at)
                  VALUES (@OrderId, @Total, @Method, @Status, @Received, @Change,
                          @ConfirmedBy, IF(@Paid = 1, NOW(), NULL))",
                new { OrderId = orderId, Total = total, Method = paymentMethod,
                      Status = paymentStatus, Received = received, Change = change,
                      ConfirmedBy = isPaid ? (ulong?)handlerId : null,
                      Paid = isPaid ? 1 : 0 }, tx);

            await conn.ExecuteAsync(
                @"INSERT INTO order_status_log (order_id, status, note, changed_by)
                  VALUES (@OrderId, 'diterima', @Note, @ChangedBy)",
                new { OrderId = orderId, Note = isPaid
                        ? "Pesanan diterima & pembayaran dikonfirmasi Lunas di kasir"
                        : "Pesanan diterima (Belum Bayar - pelunasan sebelum pengambilan)",
                      ChangedBy = handlerId }, tx);

            tx.Commit();
            return RedirectToAction(nameof(Receipt), new { id = orderId });
        }
        catch
        {
            tx.Rollback();
            return Fail("Gagal menyimpan transaksi. Periksa data dan coba lagi.");
        }
    }

    [HttpGet]
    public async Task<IActionResult> Receipt(ulong id, bool reprint = false)
    {
        using var conn = _db.CreateConnection();

        var order = await conn.QueryFirstOrDefaultAsync(
            @"SELECT o.id AS Id, o.order_code AS OrderCode, o.total AS Total,
                     o.status AS Status, o.payment_status AS PaymentStatus,
                     o.notes AS Notes, o.created_at AS CreatedAt,
                     c.full_name AS CustomerName, c.phone AS CustomerPhone,
                     h.full_name AS HandlerName,
                     p.method AS PaymentMethod, p.amount_received AS AmountReceived,
                     p.change_amount AS ChangeAmount
              FROM orders o
              JOIN users c ON c.id = o.customer_id
              LEFT JOIN users h ON h.id = o.handled_by
              LEFT JOIN payments p ON p.id = (
                  SELECT p2.id FROM payments p2 WHERE p2.order_id = o.id
                  ORDER BY (p2.status = 'lunas') DESC, p2.id DESC LIMIT 1)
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
        ViewBag.Reprint = reprint;
        return View();
    }

    public class PosLineInput
    {
        public ulong ServiceId { get; set; }
        public int Quantity { get; set; }
    }
}
