using Dapper;
using MyKicksBuddy.Data;
using MyKicksBuddy.Models.Payroll;

namespace MyKicksBuddy.Repositories;

public sealed class EmployeeRepository
{
    private readonly IDbConnectionFactory _db;
    public EmployeeRepository(IDbConnectionFactory db) => _db = db;

    private const string SelectColumns = @"
        e.id AS Id, e.user_id AS UserId, e.employee_code AS EmployeeCode,
        e.full_name AS FullName, e.job_title AS JobTitle, e.phone AS Phone,
        e.hire_date AS HireDate, e.base_salary AS BaseSalary,
        e.meal_rate_per_day AS MealRatePerDay,
        e.monthly_transport_allowance AS MonthlyTransportAllowance,
        e.is_active AS IsActive, u.full_name AS AccountName";

    public async Task<IReadOnlyList<EmployeeRecord>> ListAsync(CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        var rows = await conn.QueryAsync<EmployeeRecord>(new CommandDefinition(
            "SELECT " + SelectColumns + @" FROM employees e
            LEFT JOIN users u ON u.id = e.user_id
            ORDER BY e.is_active DESC, e.employee_code ASC, e.id ASC",
            cancellationToken: ct));
        return rows.ToList();
    }

    public async Task<EmployeeRecord?> FindAsync(ulong id, CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<EmployeeRecord>(new CommandDefinition(
            "SELECT " + SelectColumns + @" FROM employees e
            LEFT JOIN users u ON u.id = e.user_id WHERE e.id = @Id",
            new { Id = id }, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<EmployeeAccountOption>> AvailableAccountsAsync(ulong employeeId, CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        var rows = await conn.QueryAsync<EmployeeAccountOption>(new CommandDefinition(@"
            SELECT u.id AS Id, u.full_name AS FullName, u.role AS Role, u.is_active AS IsActive
            FROM users u
            WHERE u.role IN ('admin','kasir')
              AND NOT EXISTS (
                  SELECT 1 FROM employees e
                  WHERE e.user_id = u.id AND e.id <> @EmployeeId
              )
              AND (u.is_active = 1 OR EXISTS (
                  SELECT 1 FROM employees e
                  WHERE e.id = @EmployeeId AND e.user_id = u.id
              ))
            ORDER BY u.full_name, u.id",
            new { EmployeeId = employeeId }, cancellationToken: ct));
        return rows.ToList();
    }

    public async Task<bool> AccountAvailableAsync(ulong userId, ulong employeeId, CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        var count = await conn.ExecuteScalarAsync<int>(new CommandDefinition(@"
            SELECT COUNT(*) FROM users u
            WHERE u.id = @UserId AND u.role IN ('admin','kasir')
              AND NOT EXISTS (
                  SELECT 1 FROM employees e
                  WHERE e.user_id = u.id AND e.id <> @EmployeeId
              )
              AND (u.is_active = 1 OR EXISTS (
                  SELECT 1 FROM employees e
                  WHERE e.id = @EmployeeId AND e.user_id = u.id
              ))",
            new { UserId = userId, EmployeeId = employeeId }, cancellationToken: ct));
        return count == 1;
    }

    public async Task CreateAsync(EmployeeForm form, ulong adminId, CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(@"
            INSERT INTO employees
                (user_id, employee_code, full_name, job_title, phone, hire_date,
                 base_salary, meal_rate_per_day, monthly_transport_allowance, created_by)
            VALUES
                (@UserId, @EmployeeCode, @FullName, @JobTitle, @Phone, @HireDate,
                 @BaseSalary, @MealRatePerDay, @MonthlyTransportAllowance, @CreatedBy)",
            new
            {
                form.UserId,
                EmployeeCode = form.EmployeeCode.Trim().ToUpperInvariant(),
                FullName = form.FullName.Trim(),
                JobTitle = form.JobTitle.Trim(),
                Phone = string.IsNullOrWhiteSpace(form.Phone) ? null : form.Phone.Trim(),
                HireDate = form.HireDate?.Date,
                form.BaseSalary,
                form.MealRatePerDay,
                form.MonthlyTransportAllowance,
                CreatedBy = adminId
            }, cancellationToken: ct));
    }

    public async Task UpdateAsync(ulong id, EmployeeForm form, CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(@"
            UPDATE employees SET
                user_id = @UserId, employee_code = @EmployeeCode,
                full_name = @FullName, job_title = @JobTitle, phone = @Phone,
                hire_date = @HireDate, base_salary = @BaseSalary,
                meal_rate_per_day = @MealRatePerDay,
                monthly_transport_allowance = @MonthlyTransportAllowance
            WHERE id = @Id",
            new
            {
                Id = id, form.UserId,
                EmployeeCode = form.EmployeeCode.Trim().ToUpperInvariant(),
                FullName = form.FullName.Trim(),
                JobTitle = form.JobTitle.Trim(),
                Phone = string.IsNullOrWhiteSpace(form.Phone) ? null : form.Phone.Trim(),
                HireDate = form.HireDate?.Date,
                form.BaseSalary, form.MealRatePerDay, form.MonthlyTransportAllowance
            }, cancellationToken: ct));
    }

    public async Task SetActiveAsync(ulong id, bool active, CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(
            "UPDATE employees SET is_active = @Active WHERE id = @Id",
            new { Id = id, Active = active }, cancellationToken: ct));
    }
}
