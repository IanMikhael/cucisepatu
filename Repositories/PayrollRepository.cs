using System.Data;
using Dapper;
using MyKicksBuddy.Data;
using MyKicksBuddy.Models.Payroll;
using MyKicksBuddy.Services;

namespace MyKicksBuddy.Repositories;

public sealed class PayrollRepository
{
    private readonly IDbConnectionFactory _db;
    private readonly PayrollCalculationService _calculator;
    public PayrollRepository(IDbConnectionFactory db, PayrollCalculationService calculator)
    { _db = db; _calculator = calculator; }

    public async Task<PayrollIndexModel> ListAsync(int year, int month, CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        var rows = await conn.QueryAsync<PayrollCandidate>(new CommandDefinition(@"
            SELECT e.id AS EmployeeId,
                CASE WHEN p.id IS NOT NULL THEN p.employee_code_snapshot ELSE e.employee_code END AS EmployeeCode,
                CASE WHEN p.id IS NOT NULL THEN p.employee_name_snapshot ELSE e.full_name END AS FullName,
                CASE WHEN p.id IS NOT NULL THEN p.job_title_snapshot ELSE e.job_title END AS JobTitle,
                e.is_active AS IsActive, a.id AS AttendanceId, p.id AS PayrollId, p.status AS Status,
                COALESCE(p.present_days, a.present_days) AS PresentDays,
                COALESCE(p.scheduled_days, a.scheduled_days) AS ScheduledDays,
                p.base_salary AS BaseSalary, p.meal_allowance AS MealAllowance,
                p.transport_allowance AS TransportAllowance, p.incentive AS Incentive,
                p.bonus AS Bonus, p.overtime_pay AS OvertimePay, p.absence_deduction AS AbsenceDeduction,
                p.deduction AS OtherDeduction, p.net_pay AS NetPay, p.total_paid AS TotalPaid,
                p.approved_at AS ApprovedAt
            FROM employees e
            LEFT JOIN employee_attendances a ON a.employee_id = e.id AND a.period_year = @Year AND a.period_month = @Month
            LEFT JOIN payrolls p ON p.employee_id = e.id AND p.period_year = @Year AND p.period_month = @Month
            WHERE (e.is_active = 1 AND (e.hire_date IS NULL OR e.hire_date <= @LastDay))
                OR a.id IS NOT NULL OR p.id IS NOT NULL
            ORDER BY e.is_active DESC, e.employee_code",
            new { Year = year, Month = month, LastDay = AttendancePeriod.LastDay(year, month) },
            cancellationToken: ct));
        return new PayrollIndexModel { Year = year, Month = month, Employees = rows.ToList() };
    }

    public async Task<IReadOnlyList<PayrollHistoryRow>> PaidHistoryAsync(int year, ulong? employeeId, CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        var rows = await conn.QueryAsync<PayrollHistoryRow>(new CommandDefinition(@"
            SELECT id AS PayrollId, employee_id AS EmployeeId,
                employee_code_snapshot AS EmployeeCode, employee_name_snapshot AS FullName,
                job_title_snapshot AS JobTitle, period_year AS Year, period_month AS Month,
                payment_date AS PaymentDate, payment_method AS PaymentMethod,
                net_pay AS NetPay, total_paid AS TotalPaid
            FROM payrolls
            WHERE employee_id IS NOT NULL AND period_year = @Year AND status = 'paid'
                AND (@EmployeeId IS NULL OR employee_id = @EmployeeId)
            ORDER BY period_month DESC, employee_code_snapshot, id DESC",
            new { Year = year, EmployeeId = employeeId }, cancellationToken: ct));
        return rows.ToList();
    }

    // All write operations take employee -> attendance -> payroll -> assignments locks.
    private static async Task<PayrollSource> LockEmployeeAsync(IDbConnection conn, IDbTransaction tx, ulong employeeId, CancellationToken ct)
    {
        var source = await conn.QuerySingleOrDefaultAsync<PayrollSource>(new CommandDefinition(@"
            SELECT id AS EmployeeId, user_id AS UserId, employee_code AS EmployeeCode,
                full_name AS FullName, job_title AS JobTitle, is_active AS IsActive, hire_date AS HireDate,
                base_salary AS BaseSalary, meal_rate_per_day AS MealRatePerDay, monthly_transport_allowance AS TransportAllowance
            FROM employees WHERE id = @EmployeeId FOR UPDATE", new { EmployeeId = employeeId }, tx, cancellationToken: ct));
        return source ?? throw new PayrollRuleException("Karyawan tidak ditemukan.");
    }

    public sealed class PayrollAttendance
    {
        public ulong AttendanceId { get; set; }
        public int ScheduledDays { get; set; }
        public int PresentDays { get; set; }
        public int PaidSickDays { get; set; }
        public int PaidPermissionDays { get; set; }
        public int PaidLeaveDays { get; set; }
        public int UnpaidPermissionDays { get; set; }
        public int UnpaidAbsenceDays { get; set; }
    }

    private static async Task<PayrollSource> SourceAsync(IDbConnection conn, IDbTransaction tx, ulong employeeId, int year, int month, CancellationToken ct)
    {
        if (!AttendancePeriod.IsValid(year, month)) throw new PayrollRuleException("Periode tidak valid.");
        var s = await LockEmployeeAsync(conn, tx, employeeId, ct);
        var args = new { EmployeeId = employeeId, Year = year, Month = month };
        var attendance = await conn.QuerySingleOrDefaultAsync<PayrollAttendance>(new CommandDefinition(@"
            SELECT id AS AttendanceId, scheduled_days AS ScheduledDays, present_days AS PresentDays,
                paid_sick_days AS PaidSickDays, paid_permission_days AS PaidPermissionDays,
                paid_leave_days AS PaidLeaveDays, unpaid_permission_days AS UnpaidPermissionDays,
                unpaid_absence_days AS UnpaidAbsenceDays
            FROM employee_attendances WHERE employee_id = @EmployeeId AND period_year = @Year AND period_month = @Month FOR UPDATE",
            args, tx, cancellationToken: ct));
        if (attendance is null) throw new PayrollRuleException("Rekap absensi belum tersedia pada periode ini.");
        var existing = await conn.QuerySingleOrDefaultAsync<ulong?>(new CommandDefinition(@"
            SELECT id FROM payrolls WHERE employee_id = @EmployeeId AND period_year = @Year AND period_month = @Month FOR UPDATE",
            args, tx, cancellationToken: ct));
        if (existing.HasValue) throw new PayrollRuleException("Payroll periode ini sudah ada. Buka rincian payroll yang tersimpan.");
        s.AttendanceId = attendance.AttendanceId;
        s.ScheduledDays = attendance.ScheduledDays;
        s.PresentDays = attendance.PresentDays;
        s.PaidSickDays = attendance.PaidSickDays;
        s.PaidPermissionDays = attendance.PaidPermissionDays;
        s.PaidLeaveDays = attendance.PaidLeaveDays;
        s.UnpaidPermissionDays = attendance.UnpaidPermissionDays;
        s.UnpaidAbsenceDays = attendance.UnpaidAbsenceDays;
        s.Year = year; s.Month = month;
        if (s.ScheduledDays > AttendancePeriod.AvailableDays(year, month, s.HireDate))
            throw new PayrollRuleException("Rekap absensi tidak sesuai tanggal mulai kerja terbaru.");

        var first = new DateTime(year, month, 1);
        var last = first.AddMonths(1);
        var dateArgs = new { EmployeeId = employeeId, Start = first, End = last };
        // Stage 6 stores completed_at as WIB local datetime and serializes writes using the employee lock.
        s.Credits = (await conn.QueryAsync<PayrollCredit>(new CommandDefinition(@"
            SELECT a.id AS AssignmentId, a.order_item_id AS ItemId, i.service_id AS ServiceId,
                s.name AS ServiceName, o.status AS OrderStatus, a.credited_qty AS Qty,
                a.unit_incentive_snapshot AS UnitAmount, a.completed_at AS CompletedAt
            FROM employee_work_assignments a JOIN order_items i ON i.id = a.order_item_id
                JOIN services s ON s.id = i.service_id JOIN orders o ON o.id = i.order_id
            WHERE a.employee_id = @EmployeeId AND a.status = 'validated' AND a.payroll_id IS NULL
                AND a.completed_at >= @Start AND a.completed_at < @End
            ORDER BY a.id FOR UPDATE", dateArgs, tx, cancellationToken: ct))).ToList();
        // Detect completed assigned work in this month (or missing completion log).
        // Other unassigned items require admin review, because their employee is unknown.
        var startEpoch = new DateTimeOffset(first, TimeSpan.FromHours(7)).ToUnixTimeSeconds();
        var endEpoch = new DateTimeOffset(last, TimeSpan.FromHours(7)).ToUnixTimeSeconds();
        s.PendingCompletedWork = await conn.ExecuteScalarAsync<int>(new CommandDefinition(@"
            SELECT COUNT(*) FROM (
                SELECT CASE WHEN o.status = 'siap_diambil' THEN
                    (SELECT MAX(UNIX_TIMESTAMP(l.created_at)) FROM order_status_log l
                        WHERE l.order_id = o.id AND l.status = 'siap_diambil')
                    ELSE COALESCE(
                        (SELECT MAX(UNIX_TIMESTAMP(l.created_at)) FROM order_status_log l
                            WHERE l.order_id = o.id AND l.status = 'siap_diambil'),
                        (SELECT MAX(UNIX_TIMESTAMP(l.created_at)) FROM order_status_log l
                            WHERE l.order_id = o.id AND l.status = 'selesai'))
                    END AS DoneEpoch
                FROM employee_work_assignments a JOIN order_items i ON i.id = a.order_item_id
                    JOIN orders o ON o.id = i.order_id
                WHERE a.employee_id = @EmployeeId AND a.status = 'assigned' AND o.status IN ('siap_diambil','selesai')
            ) p WHERE p.DoneEpoch IS NULL OR (p.DoneEpoch >= @StartEpoch AND p.DoneEpoch < @EndEpoch)",
            new { EmployeeId = employeeId, StartEpoch = startEpoch, EndEpoch = endEpoch }, tx, cancellationToken: ct));
        return s;
    }

    public async Task<PayrollSource> PreviewSourceAsync(ulong employeeId, int year, int month, CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();
        var s = await SourceAsync(conn, tx, employeeId, year, month, ct);
        tx.Commit();
        return s;
    }

    public async Task<ulong> CreateDraftAsync(PayrollDraftInput input, ulong adminId, CancellationToken ct)
    {
        if (!input.Confirm || string.IsNullOrEmpty(input.PreviewHash))
            throw new PayrollRuleException("Hitung dan konfirmasi pratinjau sebelum menyimpan draft.");
        using var conn = _db.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();
        var s = await SourceAsync(conn, tx, input.EmployeeId, input.Year, input.Month, ct);
        var c = _calculator.Calculate(s, input);
        if (!string.Equals(input.PreviewHash, c.PreviewHash, StringComparison.Ordinal))
            throw new PayrollRuleException("Data berubah setelah pratinjau. Hitung ulang sebelum menyimpan.");
        var id = await conn.ExecuteScalarAsync<ulong>(new CommandDefinition(@"
            INSERT INTO payrolls (user_id, employee_id, attendance_id, employee_name_snapshot, employee_code_snapshot,
                job_title_snapshot, period_year, period_month, scheduled_days, present_days, paid_sick_days,
                paid_permission_days, paid_leave_days, unpaid_permission_days, unpaid_absence_days,
                base_salary, meal_rate_per_day, meal_allowance, transport_allowance, incentive, bonus, overtime_pay,
                absence_deduction, deduction, gross_pay, net_pay, total_paid, status, notes, created_by)
            VALUES (@UserId,@EmployeeId,@AttendanceId,@FullName,@EmployeeCode,@JobTitle,@Year,@Month,
                @ScheduledDays,@PresentDays,@PaidSickDays,@PaidPermissionDays,@PaidLeaveDays,@UnpaidPermissionDays,
                @UnpaidAbsenceDays,@BaseSalary,@MealRatePerDay,@MealAllowance,@TransportAllowance,@Incentive,@Bonus,
                @OvertimePay,@AbsenceDeduction,@OtherDeduction,@GrossPay,@NetPay,0,'draft',@Notes,@AdminId);
            SELECT LAST_INSERT_ID();", new
            {
                s.UserId, s.EmployeeId, s.AttendanceId, s.FullName, s.EmployeeCode, s.JobTitle,
                s.Year, s.Month, s.ScheduledDays, s.PresentDays, s.PaidSickDays, s.PaidPermissionDays,
                s.PaidLeaveDays, s.UnpaidPermissionDays, s.UnpaidAbsenceDays, c.BaseSalary, s.MealRatePerDay,
                c.MealAllowance, c.TransportAllowance, c.Incentive, c.Bonus, c.OvertimePay, c.AbsenceDeduction,
                c.OtherDeduction, c.GrossPay, c.NetPay,
                Notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim(), AdminId = adminId
            }, tx, cancellationToken: ct));

        foreach (var line in c.Lines)
            await conn.ExecuteAsync(new CommandDefinition(@"
                INSERT INTO payroll_details (payroll_id,component_code,component_label,direction,quantity,unit_amount,amount,notes)
                VALUES (@PayrollId,@ComponentCode,@ComponentLabel,@Direction,@Quantity,@UnitAmount,@Amount,@Notes)",
                new { PayrollId = id, line.ComponentCode, line.ComponentLabel, line.Direction,
                    line.Quantity, line.UnitAmount, line.Amount, line.Notes }, tx, cancellationToken: ct));
        if (s.Credits.Count > 0)
        {
            // Link all eligible rows in one statement rather than trusting client-provided assignment ids.
            var first = new DateTime(s.Year, s.Month, 1);
            var updated = await conn.ExecuteAsync(new CommandDefinition(@"
                UPDATE employee_work_assignments SET payroll_id = @PayrollId
                WHERE employee_id = @EmployeeId AND status = 'validated' AND payroll_id IS NULL
                    AND completed_at >= @Start AND completed_at < @End",
                new { PayrollId = id, s.EmployeeId, Start = first, End = first.AddMonths(1) }, tx, cancellationToken: ct));
            if (updated != s.Credits.Count) throw new PayrollRuleException("Kredit pekerjaan berubah; draft tidak disimpan.");
        }
        tx.Commit();
        return id;
    }

    private const string RecordSelect = @"
        SELECT id AS Id, employee_id AS EmployeeId, employee_code_snapshot AS EmployeeCode,
            employee_name_snapshot AS FullName, job_title_snapshot AS JobTitle, period_year AS Year,
            period_month AS Month, scheduled_days AS ScheduledDays, present_days AS PresentDays,
            paid_sick_days AS PaidSickDays, paid_permission_days AS PaidPermissionDays, paid_leave_days AS PaidLeaveDays,
            unpaid_permission_days AS UnpaidPermissionDays, unpaid_absence_days AS UnpaidAbsenceDays,
            base_salary AS BaseSalary, meal_rate_per_day AS MealRatePerDay, meal_allowance AS MealAllowance,
            transport_allowance AS TransportAllowance, incentive AS Incentive, bonus AS Bonus, overtime_pay AS OvertimePay,
            absence_deduction AS AbsenceDeduction, deduction AS OtherDeduction, gross_pay AS GrossPay,
            net_pay AS NetPay, total_paid AS TotalPaid, status AS Status, notes AS Notes,
            payment_date AS PaymentDate, payment_method AS PaymentMethod,
            payment_destination_masked AS PaymentDestinationMasked, approved_at AS ApprovedAt,
            (payment_proof_path IS NOT NULL) AS HasPaymentProof
        FROM payrolls WHERE id = @Id";

    public async Task<PayrollDetailModel?> DetailAsync(ulong id, CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        var args = new { Id = id };
        using var result = await conn.QueryMultipleAsync(new CommandDefinition(RecordSelect + @";
            SELECT component_code AS ComponentCode, component_label AS ComponentLabel, direction AS Direction,
                quantity AS Quantity, unit_amount AS UnitAmount, amount AS Amount, notes AS Notes
            FROM payroll_details WHERE payroll_id = @Id ORDER BY id;
            SELECT COUNT(*) FROM employee_work_assignments WHERE payroll_id = @Id;",
            args, cancellationToken: ct));
        var row = await result.ReadSingleOrDefaultAsync<PayrollRecord>();
        if (row is null) return null;
        var lines = (await result.ReadAsync<PayrollLine>()).ToList();
        var count = await result.ReadSingleAsync<int>();
        return new PayrollDetailModel { Payroll = row, Lines = lines, CreditedItems = count };
    }

    public async Task<PayrollRecord> CancelDraftAsync(ulong id, ulong employeeId, CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();
        await LockEmployeeAsync(conn, tx, employeeId, ct);
        var p = await conn.QuerySingleOrDefaultAsync<PayrollRecord>(new CommandDefinition(
            RecordSelect + " AND employee_id = @EmployeeId FOR UPDATE", new { Id = id, EmployeeId = employeeId }, tx, cancellationToken: ct));
        if (p is null || p.Status != "draft" || p.TotalPaid != 0)
            throw new PayrollRuleException("Hanya draft yang belum disetujui dan belum dibayar yang dapat dibatalkan.");
        await conn.ExecuteAsync(new CommandDefinition(
            "UPDATE employee_work_assignments SET payroll_id = NULL WHERE payroll_id = @Id AND employee_id = @EmployeeId",
            new { Id = id, EmployeeId = employeeId }, tx, cancellationToken: ct));
        await conn.ExecuteAsync(new CommandDefinition("DELETE FROM payroll_details WHERE payroll_id = @Id",
            new { Id = id }, tx, cancellationToken: ct));
        var deleted = await conn.ExecuteAsync(new CommandDefinition(
            "DELETE FROM payrolls WHERE id = @Id AND employee_id = @EmployeeId AND status = 'draft'",
            new { Id = id, EmployeeId = employeeId }, tx, cancellationToken: ct));
        if (deleted != 1) throw new PayrollRuleException("Status payroll berubah; pembatalan dihentikan.");
        tx.Commit();
        return p;
    }
}
