using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MyKicksBuddy.Data;
using MyKicksBuddy.Models;
using MyKicksBuddy.Services;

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

        var today = DateTime.Today;
        var dayRange = new { Start = today, End = today.AddDays(1) };
        var weekRange = new { Start = today.AddDays(-6), End = today.AddDays(1) };

        ViewBag.TodayRevenue = await conn.ExecuteScalarAsync<decimal>(
            "SELECT COALESCE(SUM(o.total),0) " + TransactionReportData.PaidOrderJoin +
            " WHERE " + TransactionReportData.PaidRange, dayRange);
        var todayPaid = await conn.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) " + TransactionReportData.PaidOrderJoin +
            " WHERE " + TransactionReportData.PaidRange, dayRange);
        var todayUnpaid = await conn.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM orders o WHERE " + TransactionReportData.UnpaidRange, dayRange);
        ViewBag.TodayPaidOrders = todayPaid;
        ViewBag.TodayUnpaidOrders = todayUnpaid;
        ViewBag.TodayOrders = todayPaid + todayUnpaid;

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

        ViewBag.RevenueDays = (await conn.QueryAsync<(DateTime Day, decimal Amount)>(
            "SELECT DATE(p.paid_at) AS Day, COALESCE(SUM(o.total),0) AS Amount " +
            TransactionReportData.PaidOrderJoin + " WHERE " + TransactionReportData.PaidRange +
            " GROUP BY DATE(p.paid_at)", weekRange)).ToList();
        var topServices = await conn.QueryAsync<(string Name, long TotalTrx)>(
            "SELECT s.name AS Name, COUNT(DISTINCT o.id) AS TotalTrx " +
            TransactionReportData.PaidOrderJoin +
            " JOIN order_items oi ON oi.order_id=o.id JOIN services s ON s.id=oi.service_id WHERE " +
            TransactionReportData.PaidRange +
            " GROUP BY s.id, s.name ORDER BY TotalTrx DESC, s.name LIMIT 3", weekRange);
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

    // AK5/K5: shared order list for owner and cashier.
    [HttpGet]
    public async Task<IActionResult> OrderQueue(string? q = null, string? status = null, int page = 1)
    {
        const int pageSize = 6;
        var search = (q ?? "").Trim();
        if (search.Length > 150)
            search = search[..150];

        var filter = (status ?? "all").Trim().ToLowerInvariant();
        if (filter is not ("all" or "diterima" or "dicuci" or "siap_diambil" or "selesai"))
            filter = "all";

        // Use literal substring search and bound parameters, not wildcard interpolation.
        const string where = @"
            WHERE (@Status = 'all' OR o.status = @Status)
              AND (@Search = ''
                   OR LOCATE(LOWER(@Search), LOWER(o.order_code)) > 0
                   OR LOCATE(LOWER(@Search), LOWER(COALESCE(c.full_name, ''))) > 0)";

        using var conn = _db.CreateConnection();
        var total = await conn.ExecuteScalarAsync<long>(
            @"SELECT COUNT(*) FROM orders o
              LEFT JOIN users c ON c.id = o.customer_id" + where,
            new { Status = filter, Search = search });

        // Always return a usable page, even when a filter changes or no orders match.
        var totalPages = (int)Math.Min(int.MaxValue, Math.Max(1L, (total + pageSize - 1) / pageSize));
        page = Math.Clamp(page, 1, totalPages);
        var skip = ((long)page - 1) * pageSize;

        var items = (await conn.QueryAsync<CashierOrderRow>(
            StaffOrderSelect + where +
            " ORDER BY o.created_at DESC, o.id DESC LIMIT @Take OFFSET @Skip",
            new { Status = filter, Search = search, Take = pageSize, Skip = skip })).ToList();

        return View(new StaffOrderQueueViewModel
        {
            Orders = items,
            Search = search,
            StatusFilter = filter,
            TotalCount = total,
            PageSize = pageSize,
            Page = page,
            TotalPages = totalPages,
            HasNext = page < totalPages
        });
    }

    // AK6 / K6: operational detail and authorized staff actions.
    [HttpGet]
    public async Task<IActionResult> OrderDetail(ulong id)
    {
        const string sql = @"
            SELECT o.id AS Id, o.order_code AS OrderCode, o.status AS Status,
                   o.payment_status AS PaymentStatus, o.total AS Total, o.created_at AS CreatedAt,
                   COALESCE(c.full_name, '-') AS CustomerName, COALESCE(c.phone, '-') AS CustomerPhone,
                   COALESCE(h.full_name, '-') AS HandlerName,
                   p.method AS PaymentMethod, p.paid_at AS ConfirmedAt,
                   confirmer.full_name AS ConfirmedByName
            FROM orders o
            LEFT JOIN users c ON c.id = o.customer_id
            LEFT JOIN users h ON h.id = o.handled_by
            LEFT JOIN payments p ON p.id = (
                SELECT p2.id FROM payments p2 WHERE p2.order_id = o.id
                ORDER BY (p2.status = 'lunas') DESC, p2.id DESC LIMIT 1)
            LEFT JOIN users confirmer ON confirmer.id = p.confirmed_by
            WHERE o.id = @Id;

            SELECT COALESCE(s.name, 'Layanan') AS ServiceName, oi.qty AS Quantity,
                   oi.shoe_description AS ShoeDescription, oi.subtotal AS Subtotal
            FROM order_items oi LEFT JOIN services s ON s.id = oi.service_id
            WHERE oi.order_id = @Id ORDER BY oi.id;

            SELECT l.status AS Status, l.note AS Note, l.created_at AS CreatedAt,
                   COALESCE(u.full_name, '-') AS ActorName, u.role AS ActorRole
            FROM order_status_log l LEFT JOIN users u ON u.id = l.changed_by
            WHERE l.order_id = @Id ORDER BY l.created_at, l.id;";

        using var conn = _db.CreateConnection();
        using var result = await conn.QueryMultipleAsync(sql, new { Id = id });
        var model = await result.ReadSingleOrDefaultAsync<StaffOrderDetailViewModel>();
        if (model is null) return NotFound();
        model.Items = (await result.ReadAsync<StaffOrderDetailItem>()).ToList();
        model.History = (await result.ReadAsync<StaffOrderHistoryEntry>()).ToList();
        return View(model);
    }

    private bool TryGetOrderStaffId(out ulong staffId) =>
        ulong.TryParse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value,
            out staffId) && staffId != 0;

    private IActionResult OrderFailure(ulong id, string message)
    {
        TempData["OrderError"] = message;
        return RedirectToAction(nameof(OrderDetail), new { id });
    }

    private IActionResult OrderSuccess(ulong id, string message)
    {
        TempData["OrderSuccess"] = message;
        return RedirectToAction(nameof(OrderDetail), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateOrderStatus(
        ulong id, string? expectedStatus, string? newStatus, string? note)
    {
        if (!TryGetOrderStaffId(out var staffId)) return Forbid();
        if (!ModelState.IsValid || id == 0 || string.IsNullOrWhiteSpace(newStatus))
            return OrderFailure(id, "Pilih status pesanan yang valid.");
        var cleanNote = (note ?? "").Trim();
        if (cleanNote.Length > 255)
            return OrderFailure(id, "Catatan maksimal 255 karakter.");

        using var conn = _db.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();

        try
        {
            var order = await conn.QuerySingleOrDefaultAsync<StaffOrderMutationRow>(
                @"SELECT id AS Id, status AS Status, payment_status AS PaymentStatus, total AS Total
                  FROM orders WHERE id = @Id FOR UPDATE", new { Id = id }, tx);
            if (order is null) return NotFound();

            if (await conn.ExecuteScalarAsync<long>(
                "SELECT COUNT(*) FROM users WHERE id = @StaffId AND is_active = 1 AND role IN ('admin','kasir')",
                new { StaffId = staffId }, tx) != 1)
                return Forbid();

            // Reject stale, repeated, backwards, or unauthorized transitions.
            if (order.Status != expectedStatus)
                return OrderFailure(id, "Status pesanan sudah berubah. Periksa data terbaru.");
            if (newStatus == "selesai" && order.PaymentStatus != "lunas")
                return OrderFailure(id, "Konfirmasi pembayaran terlebih dahulu sebelum menyelesaikan pesanan.");
            if (!StaffOrderWorkflow.CanTransition(order.Status, newStatus, order.PaymentStatus))
                return OrderFailure(id, "Perubahan status tersebut tidak diperbolehkan.");

            var affected = await conn.ExecuteAsync(
                @"UPDATE orders SET status = @NewStatus, updated_at = CURRENT_TIMESTAMP
                  WHERE id = @Id AND status = @ExpectedStatus
                    AND (@NewStatus <> 'selesai' OR payment_status = 'lunas')",
                new { Id = id, NewStatus = newStatus, ExpectedStatus = expectedStatus }, tx);
            if (affected != 1)
                return OrderFailure(id, "Status pesanan berubah. Muat ulang dan coba lagi.");

            // Record only the actual selected transition; never fabricate skipped timestamps.
            await conn.ExecuteAsync(
                @"INSERT INTO order_status_log (order_id, status, note, changed_by)
                  VALUES (@Id, @NewStatus, @Note, @StaffId)",
                new { Id = id, NewStatus = newStatus,
                      Note = cleanNote.Length == 0 ? null : cleanNote, StaffId = staffId }, tx);
            tx.Commit();
            return OrderSuccess(id, "Status pesanan berhasil diperbarui.");
        }
        catch
        {
            tx.Rollback();
            return OrderFailure(id, "Gagal memperbarui status. Periksa data dan coba kembali.");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmOrderPayment(
        ulong id, string? method, string? amountReceived, long? quotedCents, bool qrisConfirmed = false)
    {
        if (!TryGetOrderStaffId(out var staffId)) return Forbid();
        if (!ModelState.IsValid || id == 0 || quotedCents is null ||
            method is not ("tunai" or "qris_toko"))
            return OrderFailure(id, "Data konfirmasi pembayaran tidak valid.");

        using var conn = _db.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            // Both update actions lock the same order row, serializing status and payment changes.
            var order = await conn.QuerySingleOrDefaultAsync<StaffOrderMutationRow>(
                @"SELECT id AS Id, status AS Status, payment_status AS PaymentStatus, total AS Total
                  FROM orders WHERE id = @Id FOR UPDATE", new { Id = id }, tx);
            if (order is null) return NotFound();
            if (await conn.ExecuteScalarAsync<long>(
                "SELECT COUNT(*) FROM users WHERE id = @StaffId AND is_active = 1 AND role IN ('admin','kasir')",
                new { StaffId = staffId }, tx) != 1)
                return Forbid();

            if (order.PaymentStatus == "lunas")
                return OrderFailure(id, "Pembayaran sudah tercatat lunas. Tidak ada pembayaran tambahan.");
            if (order.PaymentStatus != "belum_bayar" || !StaffOrderWorkflow.IsActive(order.Status))
                return OrderFailure(id, "Pesanan ini tidak dapat dikonfirmasi melalui alur pelunasan aktif.");

            const decimal maxAmount = 9999999999.99m;
            if (order.Total < 0 || order.Total > maxAmount || order.Total * 100m != quotedCents.Value)
                return OrderFailure(id, "Nominal transaksi berubah atau tidak valid. Periksa dana yang diterima; jangan bayar ulang.");

            decimal received;
            decimal change;
            if (method == "tunai")
            {
                if (!decimal.TryParse(amountReceived, System.Globalization.NumberStyles.AllowDecimalPoint,
                        System.Globalization.CultureInfo.InvariantCulture, out received)
                    || received < order.Total || received > maxAmount
                    || decimal.Round(received, 2) != received)
                    return OrderFailure(id, "Uang diterima harus valid dan minimal sebesar total transaksi.");
                change = received - order.Total;
            }
            else
            {
                if (!qrisConfirmed)
                    return OrderFailure(id, "Pastikan nominal QRIS dan dana sudah diterima oleh toko.");
                received = order.Total;
                change = 0m;
            }

            // Update the most recent unpaid payment; do not create a second paid record.
            var payments = (await conn.QueryAsync<StaffOrderPaymentRow>(
                @"SELECT id AS Id, status AS Status FROM payments
                  WHERE order_id = @Id ORDER BY id DESC FOR UPDATE", new { Id = id }, tx)).ToList();
            if (payments.Any(p => p.Status != "belum_bayar"))
                return OrderFailure(id, "Riwayat pembayaran tidak konsisten. Periksa data sebelum konfirmasi.");

            if (payments.Count > 0)
            {
                var changed = await conn.ExecuteAsync(
                    @"UPDATE payments SET gross_amount = @Total, method = @Method, status = 'lunas',
                          amount_received = @Received, change_amount = @Change,
                          confirmed_by = @StaffId, paid_at = NOW()
                      WHERE id = @PaymentId AND order_id = @Id AND status = 'belum_bayar'",
                    new { Id = id, PaymentId = payments[0].Id, Total = order.Total,
                          Method = method, Received = received, Change = change, StaffId = staffId }, tx);
                if (changed != 1)
                    return OrderFailure(id, "Pembayaran sudah berubah. Periksa transaksi terbaru.");
            }
            else
            {
                // Older local orders may not have a pending payment row yet.
                await conn.ExecuteAsync(
                    @"INSERT INTO payments (order_id, gross_amount, method, status,
                        amount_received, change_amount, confirmed_by, paid_at)
                      VALUES (@Id, @Total, @Method, 'lunas', @Received, @Change, @StaffId, NOW())",
                    new { Id = id, Total = order.Total, Method = method,
                          Received = received, Change = change, StaffId = staffId }, tx);
            }

            var affected = await conn.ExecuteAsync(
                @"UPDATE orders SET payment_status = 'lunas', payment_expires_at = NULL,
                      updated_at = CURRENT_TIMESTAMP
                  WHERE id = @Id AND payment_status = 'belum_bayar'",
                new { Id = id }, tx);
            if (affected != 1)
                return OrderFailure(id, "Pembayaran sudah berubah. Periksa transaksi terbaru.");

            // Payment confirmation never advances the shoe-care status by itself.
            tx.Commit();
            return OrderSuccess(id, "Pembayaran berhasil dikonfirmasi lunas.");
        }
        catch
        {
            tx.Rollback();
            return OrderFailure(id, "Gagal mengonfirmasi pembayaran. Periksa catatan transaksi sebelum mencoba lagi.");
        }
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
