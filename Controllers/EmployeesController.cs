using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MyKicksBuddy.Models.Payroll;
using MyKicksBuddy.Repositories;
using MySqlConnector;

namespace MyKicksBuddy.Controllers;

[Authorize(Roles = "admin")]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
// Retained source for archive/reference only; no legacy routes are exposed.
[NonController]
public sealed class EmployeesController : Controller
{
    private readonly EmployeeRepository _repository;
    private readonly ILogger<EmployeesController> _logger;

    public EmployeesController(EmployeeRepository repository, ILogger<EmployeesController> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? q, string? status, CancellationToken ct)
    {
        var search = (q ?? "").Trim();
        if (search.Length > 150) search = search[..150];
        var filter = status is "active" or "inactive" ? status : "all";
        var all = await _repository.ListAsync(ct);
        var rows = all.Where(e =>
            (filter == "all" || (filter == "active" ? e.IsActive : !e.IsActive)) &&
            (search.Length == 0 ||
             e.EmployeeCode.Contains(search, StringComparison.OrdinalIgnoreCase) ||
             e.FullName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
             e.JobTitle.Contains(search, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        return View(new EmployeeIndexViewModel
        {
            Employees = rows, Search = search, Status = filter,
            Total = all.Count, Active = all.Count(e => e.IsActive),
            Inactive = all.Count(e => !e.IsActive)
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        await PopulateAccountsAsync(0, ct);
        return View("Form", new EmployeeForm());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(EmployeeForm form, CancellationToken ct)
    {
        form.Id = 0;
        ModelState.Remove(nameof(EmployeeForm.Id));
        if (!TryAdminId(out var adminId)) return Forbid();

        await ValidateAccountAsync(form, ct);
        if (ModelState.IsValid)
        {
            try
            {
                await _repository.CreateAsync(form, adminId, ct);
                TempData["Success"] = "Karyawan berhasil ditambahkan.";
                return RedirectToAction(nameof(Index));
            }
            catch (MySqlException ex) when (ex.Number == 1062)
            {
                ModelState.AddModelError("", "Kode karyawan atau akun staf sudah digunakan.");
            }
            catch (MySqlException ex)
            {
                _logger.LogError("Gagal menyimpan data master karyawan. Kode MySQL: {ErrorCode}", ex.Number);
                ModelState.AddModelError("", "Data gagal disimpan. Silakan coba lagi.");
            }
        }

        await PopulateAccountsAsync(0, ct);
        return View("Form", form);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(ulong id, CancellationToken ct)
    {
        var employee = await _repository.FindAsync(id, ct);
        if (employee is null) return NotFound();
        await PopulateAccountsAsync(id, ct);
        return View("Form", EmployeeForm.FromRecord(employee));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit([FromRoute] ulong id, EmployeeForm form, CancellationToken ct)
    {
        if (!TryAdminId(out _)) return Forbid();
        if (await _repository.FindAsync(id, ct) is null) return NotFound();
        form.Id = id;
        ModelState.Remove(nameof(EmployeeForm.Id));

        await ValidateAccountAsync(form, ct);
        if (ModelState.IsValid)
        {
            try
            {
                await _repository.UpdateAsync(id, form, ct);
                TempData["Success"] = "Data karyawan berhasil diperbarui.";
                return RedirectToAction(nameof(Index));
            }
            catch (MySqlException ex) when (ex.Number == 1062)
            {
                ModelState.AddModelError("", "Kode karyawan atau akun staf sudah digunakan.");
            }
            catch (MySqlException ex)
            {
                _logger.LogError("Gagal memperbarui data master karyawan. Kode MySQL: {ErrorCode}", ex.Number);
                ModelState.AddModelError("", "Data gagal diperbarui. Silakan coba lagi.");
            }
        }

        await PopulateAccountsAsync(id, ct);
        return View("Form", form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActive(ulong id, bool active, CancellationToken ct)
    {
        if (!TryAdminId(out _)) return Forbid();
        if (await _repository.FindAsync(id, ct) is null) return NotFound();
        await _repository.SetActiveAsync(id, active, ct);
        TempData["Success"] = active ? "Karyawan diaktifkan kembali." : "Karyawan dinonaktifkan.";
        return RedirectToAction(nameof(Index));
    }

    private bool TryAdminId(out ulong id) =>
        ulong.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out id) && id > 0;

    private async Task PopulateAccountsAsync(ulong id, CancellationToken ct)
    {
        var accounts = await _repository.AvailableAccountsAsync(id, ct);
        ViewBag.Accounts = accounts.Select(a => new SelectListItem
        {
            Value = a.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Text = a.FullName + " (" + a.Role + (a.IsActive ? "" : ", nonaktif") + ")"
        }).ToList();
    }

    private async Task ValidateAccountAsync(EmployeeForm form, CancellationToken ct)
    {
        if (form.UserId.HasValue &&
            !await _repository.AccountAvailableAsync(form.UserId.Value, form.Id, ct))
            ModelState.AddModelError(nameof(EmployeeForm.UserId), "Akun staf tidak tersedia untuk karyawan ini.");
    }
}
