using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MyKicksBuddy.Data;
using MyKicksBuddy.Models;
using MySqlConnector;

namespace MyKicksBuddy.Controllers;

[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = "admin")]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class CashierAccountsController : Controller
{
    private readonly IDbConnectionFactory _db;
    private const string IdentifierLock = "mkb_cashier_identifier_write_v1";

    public CashierAccountsController(IDbConnectionFactory db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var end = DateTime.Today;
        var start = end.AddDays(-6);
        using var conn = _db.CreateConnection();
        var accounts = (await conn.QueryAsync<CashierAccountRow>(
            @"SELECT u.id AS Id, u.full_name AS FullName, u.email AS Email, u.phone AS Phone,
                     u.is_active AS IsActive, u.monthly_salary AS MonthlySalary,
                     (SELECT COUNT(*) FROM orders o
                      WHERE o.handled_by = u.id AND o.created_at >= @Start
                        AND o.created_at < @EndExclusive) AS Transactions
              FROM users u WHERE u.role = 'kasir'
              ORDER BY u.is_active DESC, u.full_name, u.id",
            new { Start = start, EndExclusive = end.AddDays(1) })).ToList();
        return View(new CashierAccountList { Start = start, End = end, Accounts = accounts });
    }

    [HttpGet]
    public async Task<IActionResult> Form(ulong? id)
    {
        if (!id.HasValue || id.Value == 0) return View(new CashierAccountForm());
        using var conn = _db.CreateConnection();
        var form = await conn.QuerySingleOrDefaultAsync<CashierAccountForm>(
            @"SELECT id AS Id, full_name AS FullName, COALESCE(email,'') AS Email,
                     phone AS Phone, is_active AS IsActive, monthly_salary AS MonthlySalary
              FROM users WHERE id = @Id AND role = 'kasir'", new { Id = id.Value });
        return form is null ? NotFound() : View(form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Form(CashierAccountForm form)
    {
        var creating = form.Id == 0;
        form.FullName = (form.FullName ?? "").Trim();
        form.Email = (form.Email ?? "").Trim();
        form.Phone = (form.Phone ?? "").Trim().Replace(" ", "").Replace("-", "");

        if (form.FullName.Length is < 1 or > 150)
            ModelState.AddModelError(nameof(form.FullName), "Nama lengkap wajib diisi, maksimal 150 karakter.");
        if (form.Email.Length is < 1 or > 150 || !new EmailAddressAttribute().IsValid(form.Email))
            ModelState.AddModelError(nameof(form.Email), "Masukkan email yang valid.");
        if (!Regex.IsMatch(form.Phone, @"^\+?[0-9]{8,15}$"))
            ModelState.AddModelError(nameof(form.Phone), "Masukkan nomor HP yang valid, 8–15 digit.");
        if (form.MonthlySalary is null || form.MonthlySalary < 1 || form.MonthlySalary > CashierAccountForm.MaximumMonthlySalary)
            ModelState.AddModelError(nameof(form.MonthlySalary), "Gaji pokok wajib berupa rupiah bulat antara Rp1 dan Rp9.999.999.999.");
        if (creating && !ValidPassword(form.Password))
            ModelState.AddModelError(nameof(form.Password), "Kata sandi awal harus 8–128 karakter dan tidak hanya spasi.");

        if (!ModelState.IsValid) return View(form);

        using var conn = _db.CreateConnection();
        conn.Open();
        if (await conn.ExecuteScalarAsync<long?>("SELECT GET_LOCK(@Name, 5)", new { Name = IdentifierLock }) != 1)
        {
            ModelState.AddModelError("", "Pengelolaan akun sedang sibuk. Silakan coba lagi.");
            return View(form);
        }
        try
        {
            if (!creating && await conn.ExecuteScalarAsync<long>(
                "SELECT COUNT(*) FROM users WHERE id = @Id AND role = 'kasir'", new { form.Id }) != 1)
                return NotFound();

            if (await conn.ExecuteScalarAsync<long>(
                "SELECT COUNT(*) FROM users WHERE email = @Email AND id <> @Id",
                new { form.Email, form.Id }) != 0)
                ModelState.AddModelError(nameof(form.Email), "Email sudah digunakan akun lain.");

            // Only staff identifiers participate in staff login. Customer phone numbers are separate.
            if (await conn.ExecuteScalarAsync<long>(
                @"SELECT COUNT(*) FROM users WHERE role IN ('admin','kasir') AND id <> @Id
                  AND REPLACE(REPLACE(phone,' ',''),'-','') = @Phone",
                new { form.Phone, form.Id }) != 0)
                ModelState.AddModelError(nameof(form.Phone), "Nomor HP sudah digunakan akun staf lain.");

            if (!ModelState.IsValid) return View(form);

            var stamp = Guid.NewGuid().ToString("N");
            if (creating)
            {
                var user = new UserModel { Role = "kasir", FullName = form.FullName,
                    Email = form.Email, Phone = form.Phone, IsActive = form.IsActive };
                var hash = new PasswordHasher<UserModel>().HashPassword(user, form.Password!);
                await conn.ExecuteAsync(
                    @"INSERT INTO users (role, full_name, email, phone, password_hash, security_stamp, is_active, monthly_salary)
                      VALUES ('kasir', @FullName, @Email, @Phone, @Hash, @Stamp, @IsActive, @MonthlySalary)",
                    new { form.FullName, form.Email, form.Phone, Hash = hash, Stamp = stamp, form.IsActive, form.MonthlySalary });
            }
            else
            {
                // Role and password are not editable through this form.
                var affected = await conn.ExecuteAsync(
                    @"UPDATE users SET full_name=@FullName, email=@Email, phone=@Phone,
                              is_active=@IsActive, security_stamp=@Stamp, monthly_salary=@MonthlySalary
                      WHERE id=@Id AND role='kasir'",
                    new { form.Id, form.FullName, form.Email, form.Phone, form.IsActive, Stamp = stamp, form.MonthlySalary });
                if (affected != 1) return NotFound();
            }
            TempData["CashierNotice"] = creating ? "Akun kasir berhasil dibuat." : "Akun kasir berhasil diperbarui.";
            return RedirectToAction(nameof(Index));
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            ModelState.AddModelError("", "Email atau identitas akun telah digunakan. Periksa data kembali.");
            return View(form);
        }
        finally
        {
            await conn.ExecuteScalarAsync<long?>("SELECT RELEASE_LOCK(@Name)", new { Name = IdentifierLock });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(ulong id, bool? desiredActive, bool? expectedActive)
    {
        if (desiredActive is null || expectedActive is null || desiredActive == expectedActive)
            return BadRequest("Status akun tidak valid.");
        using var conn = _db.CreateConnection();
        var affected = await conn.ExecuteAsync(
            @"UPDATE users SET is_active=@DesiredActive, security_stamp=@Stamp
              WHERE id=@Id AND role='kasir' AND is_active=@ExpectedActive",
            new { Id = id, DesiredActive = desiredActive.Value, ExpectedActive = expectedActive.Value,
                  Stamp = Guid.NewGuid().ToString("N") });
        if (affected != 1)
        {
            TempData["CashierError"] = "Akun tidak ditemukan atau status sudah berubah. Periksa kembali.";
            return RedirectToAction(nameof(Index));
        }
        TempData["CashierNotice"] = desiredActive.Value ? "Akun kasir diaktifkan." : "Akun kasir dinonaktifkan.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> ResetPassword(ulong id)
    {
        if (!await LoadResetIdentity(id)) return NotFound();
        return View(new CashierResetForm { Id = id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(CashierResetForm form)
    {
        if (!await LoadResetIdentity(form.Id)) return NotFound();
        if (!ValidPassword(form.Password))
            ModelState.AddModelError(nameof(form.Password), "Kata sandi baru harus 8–128 karakter dan tidak hanya spasi.");
        if (!string.Equals(form.Password, form.ConfirmPassword, StringComparison.Ordinal))
            ModelState.AddModelError(nameof(form.ConfirmPassword), "Konfirmasi kata sandi tidak sama.");
        if (!ModelState.IsValid) return View(form);

        var hash = new PasswordHasher<UserModel>().HashPassword(new UserModel { Id = form.Id, Role = "kasir" }, form.Password!);
        using var conn = _db.CreateConnection();
        var affected = await conn.ExecuteAsync(
            @"UPDATE users SET password_hash=@Hash, security_stamp=@Stamp
              WHERE id=@Id AND role='kasir'",
            new { form.Id, Hash = hash, Stamp = Guid.NewGuid().ToString("N") });
        if (affected != 1) return NotFound();
        TempData["CashierNotice"] = "Kata sandi kasir berhasil direset. Sesi lama tidak berlaku lagi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<bool> LoadResetIdentity(ulong id)
    {
        using var conn = _db.CreateConnection();
        var name = await conn.QuerySingleOrDefaultAsync<string>(
            "SELECT full_name FROM users WHERE id=@Id AND role='kasir'", new { Id = id });
        ViewData["CashierName"] = name;
        return name is not null;
    }

    private static bool ValidPassword(string? password) =>
        password is { Length: >= 8 and <= 128 } && !string.IsNullOrWhiteSpace(password);
}
