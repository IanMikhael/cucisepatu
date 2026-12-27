using System.Security.Claims;
using Dapper;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using MyKicksBuddy.Data;
using MyKicksBuddy.Models;
using MyKicksBuddy.Services;

namespace MyKicksBuddy.Controllers;

public class AuthController : Controller
{
    private readonly IDbConnectionFactory _db;

    public AuthController(IDbConnectionFactory db)
    {
        _db = db;
    }

    [HttpGet]
    public IActionResult Login()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Dashboard");

        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(string identifier, string password)
    {
        if (string.IsNullOrWhiteSpace(identifier) || string.IsNullOrWhiteSpace(password))
        {
            ViewBag.Error = "Email / No. HP dan kata sandi wajib diisi.";
            return View();
        }

        using var conn = _db.CreateConnection();
        var cleanIdentifier = identifier.Trim();
        var normalizedPhone = cleanIdentifier.Replace(" ", "").Replace("-", "");
        var phone = System.Text.RegularExpressions.Regex.IsMatch(normalizedPhone, @"^\+?[0-9]{8,15}$")
            ? normalizedPhone : null;
        var matched = (await conn.QueryAsync<UserModel>(
            @"SELECT id AS Id, role AS Role, full_name AS FullName, email AS Email,
                     phone AS Phone, password_hash AS PasswordHash, is_active AS IsActive,
                     security_stamp AS SecurityStamp
              FROM users
              WHERE role IN ('admin', 'kasir')
                AND (email = @Identifier OR phone = @Identifier
                     OR REPLACE(REPLACE(phone, ' ', ''), '-', '') = @Phone)
              LIMIT 2",
            new { Identifier = cleanIdentifier, Phone = phone }
        )).ToList();
        // An ambiguous legacy identifier must not sign in as an arbitrary account.
        var user = matched.Count == 1 ? matched[0] : null;

        if (user == null || !user.IsActive)
        {
            ViewBag.Error = "Akun tidak ditemukan atau sedang nonaktif.";
            return View();
        }

        var verification = PasswordVerificationResult.Failed;
        if (!string.IsNullOrWhiteSpace(user.PasswordHash))
        {
            try
            {
                verification = new PasswordHasher<UserModel>().VerifyHashedPassword(user, user.PasswordHash, password);
            }
            catch (FormatException) { }
            catch (ArgumentException) { }
        }
        if (verification == PasswordVerificationResult.Failed)
        {
            ViewBag.Error = "Kata sandi salah.";
            return View();
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            var hash = new PasswordHasher<UserModel>().HashPassword(user, password);
            // Do not overwrite a concurrently reset password.
            var changed = await conn.ExecuteAsync(
                @"UPDATE users SET password_hash = @Hash
                  WHERE id = @Id AND password_hash = @OldHash
                    AND security_stamp <=> @SecurityStamp AND is_active = 1",
                new { Hash = hash, user.Id, OldHash = user.PasswordHash, user.SecurityStamp });
            if (changed != 1)
            {
                ViewBag.Error = "Data akun berubah. Silakan login kembali.";
                return View();
            }
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Role, user.Role),
            new(ClaimTypes.Email, user.Email ?? ""),
            new(StaffSessionValidator.StampClaim, user.SecurityStamp ?? "")
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity)
        );

        return RedirectToAction("Index", "Dashboard");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Login");
    }
}
