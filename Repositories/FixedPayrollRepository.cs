using System.Data;
using Dapper;
using MyKicksBuddy.Data;
using MyKicksBuddy.Models.Payroll;

namespace MyKicksBuddy.Repositories;

public sealed class FixedPayrollRepository
{
    private readonly IDbConnectionFactory _db;
    public FixedPayrollRepository(IDbConnectionFactory db) => _db = db;

    // Include inactive cashiers with saved records; never derive eligibility from
    // orders handled, employee attendance or incentive credits.
    // Map legacy records by both linked account IDs, conservatively excluding
    // the same cashier/period from a second payroll (even an old draft).
    private const string ListSql = @"
        SELECT u.id AS CashierId, COALESCE(f.cashier_name_snapshot, u.full_name) AS FullName,
               u.is_active AS IsActive, u.monthly_salary AS CurrentSalary,
               f.id AS PayrollId, f.salary_amount AS SalaryAmount, f.status AS StoredStatus,
               COALESCE(f.is_simulation, 0) AS IsSimulation,
               f.payment_method AS PaymentMethod, f.payment_date AS PaymentDate,
               COALESCE(a.LegacyCount, 0) AS LegacyCount, a.LegacyPaidId AS LegacyPaidId
        FROM users u
        LEFT JOIN cashier_payrolls f ON f.cashier_id = u.id
            AND f.period_year = @Year AND f.period_month = @Month
        LEFT JOIN (
            SELECT m.cashier_id, COUNT(*) AS LegacyCount,
                   CASE WHEN COUNT(*) = 1 THEN MAX(CASE WHEN m.status = 'paid' THEN m.legacy_id END) END AS LegacyPaidId
            FROM (
                SELECT p.id AS legacy_id, p.user_id AS cashier_id, p.status
                FROM payrolls p
                WHERE p.period_year = @Year AND p.period_month = @Month AND p.user_id IS NOT NULL
                UNION
                SELECT p.id AS legacy_id, e.user_id AS cashier_id, p.status
                FROM payrolls p JOIN employees e ON e.id = p.employee_id
                WHERE p.period_year = @Year AND p.period_month = @Month AND e.user_id IS NOT NULL
            ) m
            GROUP BY m.cashier_id
        ) a ON a.cashier_id = u.id
        WHERE u.role = 'kasir'
            AND ((u.is_active = 1 AND u.created_at < @EndExclusive)
                 OR f.id IS NOT NULL OR a.LegacyCount IS NOT NULL)
        ORDER BY u.is_active DESC, u.full_name, u.id";

    private static object PeriodArgs(int year, int month) => new
    {
        Year = year, Month = month, EndExclusive = FixedPayrollPeriod.EndExclusive(year, month)
    };

    private static async Task<List<FixedPayrollRow>> LoadRowsAsync(
        IDbConnection conn, IDbTransaction? tx, int year, int month, CancellationToken ct)
    {
        var rows = await conn.QueryAsync<FixedPayrollRow>(new CommandDefinition(
            ListSql, PeriodArgs(year, month), tx, cancellationToken: ct));
        return rows.ToList();
    }

    public async Task<FixedPayrollIndexModel> ListAsync(int year, int month, CancellationToken ct)
    {
        if (!FixedPayrollPeriod.IsValid(year, month))
            throw new FixedPayrollRuleException("Periode penggajian tidak valid.");
        using var conn = _db.CreateConnection();
        return new FixedPayrollIndexModel
        {
            Year = year, Month = month,
            Rows = await LoadRowsAsync(conn, null, year, month, ct)
        };
    }

    public async Task<int> ProcessAsync(int year, int month, bool confirmHistorical, ulong adminId, CancellationToken ct)
    {
        if (adminId == 0 || !FixedPayrollPeriod.IsValid(year, month))
            throw new FixedPayrollRuleException("Periode atau identitas Owner tidak valid.");
        if (FixedPayrollPeriod.IsHistorical(year, month) && !confirmHistorical)
            throw new FixedPayrollRuleException("Konfirmasi penggunaan data akun dan gaji saat ini untuk periode lampau.");

        using var conn = _db.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction(IsolationLevel.ReadCommitted);
        // Lock eligible account rows in a deterministic order. A concurrent account
        // edit cannot alter the salary in the middle of the snapshot transaction.
        // A repeated process observes committed snapshots under READ COMMITTED.
        var ids = (await conn.QueryAsync<ulong>(new CommandDefinition(@"
            SELECT id FROM users
            WHERE role = 'kasir' AND is_active = 1 AND created_at < @EndExclusive
            ORDER BY id FOR UPDATE", PeriodArgs(year, month), tx, cancellationToken: ct))).ToHashSet();

        var rows = await LoadRowsAsync(conn, tx, year, month, ct);
        var eligible = rows.Where(r => ids.Contains(r.CashierId)).ToList();
        if (eligible.Any(r => r.IsMissing))
            throw new FixedPayrollRuleException("Masih ada kasir aktif yang belum memiliki gaji pokok. Atur gaji terlebih dahulu.");

        var ready = eligible.Where(r => r.IsReady).OrderBy(r => r.CashierId).ToList();
        foreach (var row in ready)
        {
            if (row.CurrentSalary is null || row.CurrentSalary < 1 || row.CurrentSalary > 9_999_999_999L)
                throw new FixedPayrollRuleException("Nominal gaji tidak valid. Periksa akun kasir.");
            await conn.ExecuteAsync(new CommandDefinition(@"
                INSERT INTO cashier_payrolls
                    (cashier_id, cashier_name_snapshot, period_year, period_month,
                     salary_amount, status, created_by)
                VALUES
                    (@CashierId, @FullName, @Year, @Month, @Salary, 'unpaid', @AdminId)",
                new
                {
                    row.CashierId, row.FullName, Year = year, Month = month,
                    Salary = row.CurrentSalary.Value, AdminId = adminId
                }, tx, cancellationToken: ct));
        }
        // No partial payroll batch: a rule violation, duplicate or DB exception
        // rolls back the entire transaction through disposal before commit.
        tx.Commit();
        return ready.Count;
    }

    public async Task<FixedPayrollPaymentRecord?> PaymentAsync(ulong id, CancellationToken ct)
    {
        using var conn = _db.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<FixedPayrollPaymentRecord>(new CommandDefinition(@"
            SELECT f.id AS Id, f.cashier_id AS CashierId, f.cashier_name_snapshot AS FullName,
                   f.period_year AS Year, f.period_month AS Month, f.salary_amount AS SalaryAmount,
                   f.status AS Status, f.payment_method AS PaymentMethod, f.payment_date AS PaymentDate,
                   f.payment_destination_masked AS PaymentDestinationMasked,
                   f.payment_proof_path AS PaymentProofPath, f.paid_by AS PaidBy,
                   u.full_name AS PaidByName, f.paid_at AS PaidAt, f.is_simulation AS IsSimulation
            FROM cashier_payrolls f LEFT JOIN users u ON u.id = f.paid_by
            WHERE f.id = @Id", new { Id = id }, cancellationToken: ct));
    }

    public async Task RecordPaymentAsync(FixedPayrollPaymentRecord record, string method, DateTime date,
        string? destination, string? proofKey, ulong adminId, bool simulation, CancellationToken ct)
    {
        if (adminId == 0) throw new FixedPayrollRuleException("Identitas Owner tidak valid.");
        using var conn = _db.CreateConnection();
        // One conditional UPDATE is atomic: the first valid payment wins.
        // Never update the immutable salary or period fields.
        // Also reject any overlapping legacy payroll introduced outside this workflow.
        var affected = await conn.ExecuteAsync(new CommandDefinition(@"
            UPDATE cashier_payrolls f
            SET status = 'paid', payment_method = @Method, payment_date = @Date,
                payment_destination_masked = @Destination, payment_proof_path = @ProofKey,
                paid_by = @AdminId, paid_at = @PaidAt, is_simulation = @Simulation
            WHERE f.id = @Id AND f.status = 'unpaid'
                AND f.period_year = @Year AND f.period_month = @Month
                AND f.salary_amount = @SalaryAmount
                AND NOT EXISTS (
                    SELECT 1 FROM payrolls p LEFT JOIN employees e ON e.id = p.employee_id
                    WHERE p.period_year = f.period_year AND p.period_month = f.period_month
                        AND (p.user_id = f.cashier_id OR e.user_id = f.cashier_id)
                )",
            new
            {
                record.Id, record.Year, record.Month, record.SalaryAmount,
                Method = method, Date = date, Destination = destination,
                ProofKey = proofKey, AdminId = adminId,
                PaidAt = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime,
                Simulation = simulation
            }, cancellationToken: ct));
        if (affected != 1)
            throw new FixedPayrollRuleException("Pembayaran tidak dicatat. Gaji sudah dibayar, berubah, atau memiliki catatan lama yang bertumpang tindih. Periksa kembali.");
    }
}
