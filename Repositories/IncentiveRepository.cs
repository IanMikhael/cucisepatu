using System.Data;
using Dapper;
using MyKicksBuddy.Data;
using MyKicksBuddy.Models.Payroll;

namespace MyKicksBuddy.Repositories;

public sealed class IncentiveRepository
{
    private readonly IDbConnectionFactory _db;
    public IncentiveRepository(IDbConnectionFactory db) => _db = db;

    private const string RateSelect = @"SELECT r.id AS Id, r.service_id AS ServiceId,
        s.name AS ServiceName, r.incentive_amount AS Amount, r.effective_from AS EffectiveFrom
        FROM service_incentive_rates r JOIN services s ON s.id = r.service_id";
    private const string EmployeeSelect = @"SELECT id AS EmployeeId, employee_code AS EmployeeCode,
        full_name AS EmployeeName, is_active AS IsActive, hire_date AS HireDate FROM employees";

    public async Task<IncentiveIndexModel> RatesAsync(CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        var services = await conn.QueryAsync<IncentiveServiceRow>(new CommandDefinition(@"
            SELECT s.id AS ServiceId, s.name AS ServiceName, s.is_active AS IsActive,
                   r.incentive_amount AS Amount, r.effective_from AS EffectiveFrom
            FROM services s LEFT JOIN service_incentive_rates r ON r.id = (
                SELECT rr.id FROM service_incentive_rates rr WHERE rr.service_id = s.id
                  AND rr.effective_from <= @Today ORDER BY rr.effective_from DESC, rr.id DESC LIMIT 1
            ) ORDER BY s.is_active DESC, s.name", new { Today = IncentiveTime.Now.Date }, cancellationToken: ct));
        var history = await conn.QueryAsync<IncentiveRateRow>(new CommandDefinition(
            RateSelect + " ORDER BY r.effective_from DESC, r.id DESC", cancellationToken: ct));
        return new IncentiveIndexModel { Services = services.ToList(), History = history.ToList() };
    }

    public async Task AddRateAsync(IncentiveRateForm form, ulong adminId, CancellationToken ct)
    {
        if (form.ServiceId == 0 || form.Amount is null || form.Amount < 0 || form.Amount > 9999999999L ||
            form.EffectiveFrom is null || form.EffectiveFrom.Value.Year < 2000)
            throw new WorkRuleException("Data tarif tidak valid.");
        using var conn = _db.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();
        await LockServiceAsync(conn, tx, form.ServiceId, ct);
        // Existing snapshots remain unchanged. Do not allow backdated rates
        // that would conflict with already validated work for that service.
        var period = form.EffectiveFrom.Value.Date;
        var conflict = await conn.ExecuteScalarAsync<int>(new CommandDefinition(@"
            SELECT COUNT(*) FROM employee_work_assignments a
            JOIN order_items i ON i.id = a.order_item_id
            WHERE i.service_id = @ServiceId AND a.status = 'validated' AND a.completed_at >= @Effective",
            new { form.ServiceId, Effective = period }, tx, cancellationToken: ct));
        if (conflict > 0)
            throw new WorkRuleException("Tanggal tarif bersinggungan dengan pekerjaan yang sudah tervalidasi. Pilih tanggal setelah pekerjaan tersebut.");
        await conn.ExecuteAsync(new CommandDefinition(@"
            INSERT INTO service_incentive_rates (service_id, incentive_amount, effective_from, created_by)
            VALUES (@ServiceId, @Amount, @Effective, @AdminId)",
            new { form.ServiceId, Amount = (decimal)form.Amount.Value, Effective = period, AdminId = adminId }, tx, cancellationToken: ct));
        tx.Commit();
    }

    private const string WorkSelect = @"
        SELECT i.id AS ItemId, i.order_id AS OrderId, i.service_id AS ServiceId,
            o.order_code AS OrderCode, i.shoe_description AS ShoeDescription,
            s.name AS ServiceName, i.qty AS Qty, o.status AS OrderStatus,
            CAST(UNIX_TIMESTAMP(o.created_at) AS SIGNED) AS OrderedEpoch,
            (SELECT CAST(MAX(UNIX_TIMESTAMP(l.created_at)) AS SIGNED) FROM order_status_log l
                WHERE l.order_id = o.id AND l.status = 'siap_diambil') AS ReadyEpoch,
            (SELECT CAST(MAX(UNIX_TIMESTAMP(l.created_at)) AS SIGNED) FROM order_status_log l
                WHERE l.order_id = o.id AND l.status = 'selesai') AS FinishedEpoch,
            a.id AS AssignmentId, a.employee_id AS EmployeeId,
            e.full_name AS EmployeeName, e.employee_code AS EmployeeCode, a.status AS AssignmentStatus,
            a.unit_incentive_snapshot AS UnitIncentive, a.credited_qty AS CreditedQty,
            a.completed_at AS CompletedAt, a.payroll_id AS PayrollId, a.notes AS Notes
        FROM order_items i JOIN orders o ON o.id = i.order_id JOIN services s ON s.id = i.service_id
        LEFT JOIN employee_work_assignments a ON a.order_item_id = i.id
        LEFT JOIN employees e ON e.id = a.employee_id";

    public async Task<WorkIndexModel> WorkAsync(string q, string filter, CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        var rows = (await conn.QueryAsync<WorkRow>(new CommandDefinition(WorkSelect + @"
            WHERE (@Q = '' OR LOCATE(@Q, o.order_code) > 0)
              AND (@Filter = 'all' OR (@Filter = 'unassigned' AND a.id IS NULL) OR a.status = @Filter)
            ORDER BY o.id DESC, i.id ASC LIMIT 101", new { Q = q, Filter = filter }, cancellationToken: ct))).ToList();
        return new WorkIndexModel { Search = q, Filter = filter, Rows = rows.Take(100).ToList(), HasMore = rows.Count > 100 };
    }

    public async Task<WorkDetailModel?> DetailAsync(ulong itemId, CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        var row = await conn.QuerySingleOrDefaultAsync<WorkRow>(
            new CommandDefinition(WorkSelect + " WHERE i.id = @ItemId", new { ItemId = itemId }, cancellationToken: ct));
        if (row is null) return null;
        var employees = await conn.QueryAsync<WorkEmployee>(new CommandDefinition(EmployeeSelect +
            " WHERE (is_active = 1 AND (hire_date IS NULL OR hire_date <= @Today)) OR id = @EmployeeId ORDER BY is_active DESC, employee_code",
            new { Today = IncentiveTime.Now.Date, row.EmployeeId }, cancellationToken: ct));
        var rate = row.IsEligible
            ? await FindRateAsync(conn, null, row.ServiceId, row.Completion!.Value.Date, ct)
            : null;
        return new WorkDetailModel { Work = row, Employees = employees.ToList(), Rate = rate };
    }

    private static async Task LockServiceAsync(IDbConnection conn, IDbTransaction tx, ulong serviceId, CancellationToken ct)
    {
        var id = await conn.QuerySingleOrDefaultAsync<ulong?>(new CommandDefinition(
            "SELECT id FROM services WHERE id = @Id FOR UPDATE", new { Id = serviceId }, tx, cancellationToken: ct));
        if (!id.HasValue) throw new WorkRuleException("Layanan tidak ditemukan.");
    }
    private static async Task<WorkEmployee> LockEmployeeAsync(IDbConnection conn, IDbTransaction tx, ulong employeeId, CancellationToken ct)
    {
        var employee = await conn.QuerySingleOrDefaultAsync<WorkEmployee>(new CommandDefinition(
            EmployeeSelect + " WHERE id = @Id FOR UPDATE", new { Id = employeeId }, tx, cancellationToken: ct));
        return employee ?? throw new WorkRuleException("Karyawan tidak ditemukan.");
    }

    // Lock employee first, then order/item, service and assignment. Stage 7
    // must also lock the employee before reading validated work or creating payroll.
    private static async Task<WorkRow> LockWorkAsync(IDbConnection conn, IDbTransaction tx, ulong itemId, CancellationToken ct)
    {
        var item = await conn.QuerySingleOrDefaultAsync<WorkRow>(new CommandDefinition(@"
            SELECT i.id AS ItemId, i.service_id AS ServiceId, i.order_id AS OrderId
            FROM order_items i JOIN orders o ON o.id = i.order_id
            WHERE i.id = @ItemId FOR UPDATE", new { ItemId = itemId }, tx, cancellationToken: ct));
        if (item is null) throw new WorkRuleException("Item POS tidak ditemukan.");
        await LockServiceAsync(conn, tx, item.ServiceId, ct);
        await conn.QuerySingleOrDefaultAsync<ulong?>(new CommandDefinition(@"
            SELECT id FROM employee_work_assignments WHERE order_item_id = @ItemId FOR UPDATE",
            new { ItemId = itemId }, tx, cancellationToken: ct));
        // First consistent read occurs after acquiring the row locks.
        return await conn.QuerySingleAsync<WorkRow>(new CommandDefinition(
            WorkSelect + " WHERE i.id = @ItemId", new { ItemId = itemId }, tx, cancellationToken: ct));
    }

    private static Task<IncentiveRateRow?> FindRateAsync(IDbConnection conn, IDbTransaction? tx, ulong serviceId, DateTime date, CancellationToken ct) =>
        conn.QuerySingleOrDefaultAsync<IncentiveRateRow>(new CommandDefinition(RateSelect +
            " WHERE r.service_id = @ServiceId AND r.effective_from <= @Date ORDER BY r.effective_from DESC, r.id DESC LIMIT 1" +
            (tx is null ? "" : " FOR UPDATE"), new { ServiceId = serviceId, Date = date.Date }, tx, cancellationToken: ct));

    private static async Task EnsurePeriodOpenAsync(IDbConnection conn, IDbTransaction tx, ulong employeeId, DateTime completion, CancellationToken ct)
    {
        var id = await conn.QuerySingleOrDefaultAsync<ulong?>(new CommandDefinition(@"
            SELECT id FROM payrolls WHERE employee_id = @EmployeeId AND period_year = @Year AND period_month = @Month FOR UPDATE",
            new { EmployeeId = employeeId, completion.Year, completion.Month }, tx, cancellationToken: ct));
        if (id.HasValue) throw new WorkRuleException("Payroll periode penyelesaian sudah dibuat. Pekerjaan tidak dapat diubah.");
    }

    public async Task AssignAsync(ulong itemId, ulong employeeId, string? notes, ulong adminId, CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();
        var employee = await LockEmployeeAsync(conn, tx, employeeId, ct);
        if (!employee.IsActive || employee.HireDate?.Date > IncentiveTime.Now.Date)
            throw new WorkRuleException("Pilih karyawan aktif dengan tanggal mulai kerja yang sesuai.");
        var row = await LockWorkAsync(conn, tx, itemId, ct);
        if (!row.HasWorkOrder || row.Qty < 1) throw new WorkRuleException("Item atau status pesanan tidak dapat ditugaskan.");
        if (row.PayrollId.HasValue || row.AssignmentStatus == "validated")
            throw new WorkRuleException("Pekerjaan tervalidasi harus dibatalkan terlebih dahulu sebelum ditugaskan ulang.");
        if (row.Completion.HasValue && employee.HireDate?.Date > row.Completion.Value.Date)
            throw new WorkRuleException("Karyawan belum mulai bekerja pada tanggal penyelesaian pesanan.");
        if (row.IsEligible) await EnsurePeriodOpenAsync(conn, tx, employeeId, row.Completion!.Value, ct);

        var args = new { ItemId = itemId, EmployeeId = employeeId, Notes = notes, AdminId = adminId };
        if (row.AssignmentId.HasValue)
            await conn.ExecuteAsync(new CommandDefinition(@"
                UPDATE employee_work_assignments SET employee_id = @EmployeeId, status = 'assigned',
                    assigned_by = @AdminId, notes = @Notes, incentive_rate_id = NULL, credited_qty = NULL,
                    unit_incentive_snapshot = NULL, completed_at = NULL, validated_at = NULL, validated_by = NULL
                WHERE order_item_id = @ItemId AND payroll_id IS NULL", args, tx, cancellationToken: ct));
        else
            await conn.ExecuteAsync(new CommandDefinition(@"
                INSERT INTO employee_work_assignments (order_item_id, employee_id, status, notes, assigned_by)
                VALUES (@ItemId, @EmployeeId, 'assigned', @Notes, @AdminId)", args, tx, cancellationToken: ct));
        tx.Commit();
    }

    public async Task ValidateAsync(ulong itemId, ulong employeeId, ulong adminId, CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();
        var employee = await LockEmployeeAsync(conn, tx, employeeId, ct);
        var row = await LockWorkAsync(conn, tx, itemId, ct);
        if (row.EmployeeId != employeeId || row.AssignmentStatus != "assigned" || row.PayrollId.HasValue)
            throw new WorkRuleException("Penugasan berubah, belum ditugaskan, atau sudah tervalidasi. Muat ulang halaman.");
        if (!row.IsEligible || row.Qty < 1)
            throw new WorkRuleException("Belum dapat divalidasi: pesanan harus siap diambil/selesai dan memiliki timestamp penyelesaian yang valid.");
        var completion = row.Completion!.Value;
        if (employee.HireDate?.Date > completion.Date)
            throw new WorkRuleException("Tanggal penyelesaian mendahului tanggal mulai kerja karyawan.");
        // Inactive employee can receive a historical earned credit.
        await EnsurePeriodOpenAsync(conn, tx, employeeId, completion, ct);
        var rate = await FindRateAsync(conn, tx, row.ServiceId, completion.Date, ct);
        if (rate is null) throw new WorkRuleException("Belum ada tarif yang berlaku pada tanggal pekerjaan selesai.");
        if (rate.Amount * row.Qty > 9999999999.99m)
            throw new WorkRuleException("Nominal insentif melampaui kapasitas satu komponen payroll.");
        await conn.ExecuteAsync(new CommandDefinition(@"
            UPDATE employee_work_assignments SET status = 'validated', incentive_rate_id = @RateId,
                credited_qty = @Qty, unit_incentive_snapshot = @Rate, completed_at = @CompletedAt,
                validated_at = @ValidatedAt, validated_by = @AdminId
            WHERE order_item_id = @ItemId AND status = 'assigned' AND payroll_id IS NULL",
            new { ItemId = itemId, RateId = rate.Id, row.Qty, Rate = rate.Amount,
                CompletedAt = completion, ValidatedAt = IncentiveTime.Now, AdminId = adminId }, tx, cancellationToken: ct));
        tx.Commit();
    }

    public async Task VoidAsync(ulong itemId, ulong employeeId, string reason, CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();
        await LockEmployeeAsync(conn, tx, employeeId, ct);
        var row = await LockWorkAsync(conn, tx, itemId, ct);
        if (row.EmployeeId != employeeId || row.AssignmentStatus is not ("assigned" or "validated") || row.PayrollId.HasValue)
            throw new WorkRuleException("Penugasan tidak dapat dibatalkan.");
        if (row.CompletedAt.HasValue)
            await EnsurePeriodOpenAsync(conn, tx, employeeId, row.CompletedAt.Value, ct);
        await conn.ExecuteAsync(new CommandDefinition(@"
            UPDATE employee_work_assignments SET status = 'void', notes = @Reason
            WHERE order_item_id = @ItemId AND payroll_id IS NULL",
            new { ItemId = itemId, Reason = reason }, tx, cancellationToken: ct));
        tx.Commit();
    }
}
