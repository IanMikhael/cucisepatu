using Dapper;
using MyKicksBuddy.Data;
using MyKicksBuddy.Models.Payroll;

namespace MyKicksBuddy.Repositories;

public sealed class AttendanceRepository
{
    private readonly IDbConnectionFactory _db;
    public AttendanceRepository(IDbConnectionFactory db) => _db = db;

    private const string SelectRows = @"
        SELECT e.id AS EmployeeId, e.employee_code AS EmployeeCode,
            e.full_name AS FullName, e.job_title AS JobTitle, e.hire_date AS HireDate,
            e.is_active AS IsActive, a.id AS AttendanceId,
            COALESCE(a.scheduled_days, 0) AS ScheduledDays,
            COALESCE(a.present_days, 0) AS PresentDays,
            COALESCE(a.paid_sick_days, 0) AS PaidSickDays,
            COALESCE(a.paid_permission_days, 0) AS PaidPermissionDays,
            COALESCE(a.paid_leave_days, 0) AS PaidLeaveDays,
            COALESCE(a.unpaid_permission_days, 0) AS UnpaidPermissionDays,
            COALESCE(a.unpaid_absence_days, 0) AS UnpaidAbsenceDays, a.notes AS Notes,
            EXISTS (
                SELECT 1 FROM payrolls p WHERE p.employee_id = e.id
                AND p.period_year = @Year AND p.period_month = @Month
            ) AS IsLocked
        FROM employees e LEFT JOIN employee_attendances a
            ON a.employee_id = e.id AND a.period_year = @Year AND a.period_month = @Month
        WHERE (e.hire_date IS NULL OR e.hire_date <= @LastDay OR a.id IS NOT NULL)";

    public async Task<IReadOnlyList<AttendanceRow>> ListAsync(int year, int month, CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        var rows = await conn.QueryAsync<AttendanceRow>(new CommandDefinition(
            SelectRows + " ORDER BY e.is_active DESC, e.employee_code, e.id",
            new { Year = year, Month = month, LastDay = AttendancePeriod.LastDay(year, month) },
            cancellationToken: ct));
        return rows.ToList();
    }

    public async Task<AttendanceRow?> FindAsync(ulong id, int year, int month, CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<AttendanceRow>(new CommandDefinition(
            SelectRows + " AND e.id = @Id",
            new { Id = id, Year = year, Month = month, LastDay = AttendancePeriod.LastDay(year, month) },
            cancellationToken: ct));
    }

    // Payroll generation must lock the same employee and attendance rows in
    // this order before snapshotting. Do not modify a recap referenced by payroll.
    public async Task<AttendanceSaveResult> SaveAsync(AttendanceForm form, ulong adminId, CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        if (conn.State != System.Data.ConnectionState.Open) conn.Open();
        using var tx = conn.BeginTransaction();
        var employee = await conn.QuerySingleOrDefaultAsync<AttendanceRow>(new CommandDefinition(
            "SELECT id AS EmployeeId, hire_date AS HireDate FROM employees WHERE id = @EmployeeId FOR UPDATE",
            new { form.EmployeeId }, tx, cancellationToken: ct));
        if (employee is null) return AttendanceSaveResult.NotFound;

        if (!AttendancePeriod.IsValid(form.Year, form.Month) ||
            !form.ScheduledDays.HasValue || form.ScheduledDays.Value < 1 ||
            form.ScheduledDays.Value > AttendancePeriod.AvailableDays(form.Year, form.Month, employee.HireDate))
            return AttendanceSaveResult.InvalidSchedule;

        var args = new
        {
            form.EmployeeId, form.Year, form.Month, form.ScheduledDays, form.PresentDays,
            form.PaidSickDays, form.PaidPermissionDays, form.PaidLeaveDays,
            form.UnpaidPermissionDays, form.UnpaidAbsenceDays,
            Notes = string.IsNullOrWhiteSpace(form.Notes) ? null : form.Notes.Trim(),
            AdminId = adminId
        };
        var attendanceId = await conn.QuerySingleOrDefaultAsync<ulong?>(new CommandDefinition(@"
            SELECT id FROM employee_attendances WHERE employee_id = @EmployeeId
                AND period_year = @Year AND period_month = @Month FOR UPDATE",
            args, tx, cancellationToken: ct));
        var payrollId = await conn.QuerySingleOrDefaultAsync<ulong?>(new CommandDefinition(@"
            SELECT id FROM payrolls WHERE employee_id = @EmployeeId
                AND period_year = @Year AND period_month = @Month FOR UPDATE",
            args, tx, cancellationToken: ct));
        if (payrollId.HasValue) return AttendanceSaveResult.Locked;

        if (attendanceId.HasValue)
            await conn.ExecuteAsync(new CommandDefinition(@"
                UPDATE employee_attendances SET scheduled_days = @ScheduledDays,
                    present_days = @PresentDays, paid_sick_days = @PaidSickDays,
                    paid_permission_days = @PaidPermissionDays, paid_leave_days = @PaidLeaveDays,
                    unpaid_permission_days = @UnpaidPermissionDays, unpaid_absence_days = @UnpaidAbsenceDays,
                    notes = @Notes, updated_by = @AdminId
                WHERE employee_id = @EmployeeId AND period_year = @Year AND period_month = @Month",
                args, tx, cancellationToken: ct));
        else
            await conn.ExecuteAsync(new CommandDefinition(@"
                INSERT INTO employee_attendances
                    (employee_id, period_year, period_month, scheduled_days, present_days,
                     paid_sick_days, paid_permission_days, paid_leave_days, unpaid_permission_days,
                     unpaid_absence_days, notes, created_by)
                VALUES (@EmployeeId, @Year, @Month, @ScheduledDays, @PresentDays,
                    @PaidSickDays, @PaidPermissionDays, @PaidLeaveDays, @UnpaidPermissionDays,
                    @UnpaidAbsenceDays, @Notes, @AdminId)",
                args, tx, cancellationToken: ct));

        tx.Commit();
        return AttendanceSaveResult.Saved;
    }
}
