using System.Data;
using Dapper;
using MyKicksBuddy.Data;
using MyKicksBuddy.Models.Payroll;

namespace MyKicksBuddy.Repositories;

public sealed class PayrollPaymentRepository
{
    private readonly IDbConnectionFactory _db;
    public PayrollPaymentRepository(IDbConnectionFactory db) => _db = db;

    public sealed class PaymentRow
    {
        public ulong Id { get; set; }
        public ulong AttendanceId { get; set; }
        public string Status { get; set; } = "";
        public decimal GrossPay { get; set; }
        public decimal NetPay { get; set; }
        public decimal AbsenceDeduction { get; set; }
        public decimal OtherDeduction { get; set; }
        public decimal Incentive { get; set; }
        public decimal TotalPaid { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public DateTime? PaymentDate { get; set; }
    }

    public sealed class DetailTotals
    {
        public int LineCount { get; set; }
        public decimal Earnings { get; set; }
        public decimal Deductions { get; set; }
    }
    public sealed class CreditTotals
    {
        public decimal Total { get; set; }
        public int InvalidCount { get; set; }
    }

    // Same lock order as stage 5/6/7: employee -> attendance -> payroll -> work.
    private static async Task<PaymentRow> LockAsync(IDbConnection conn, IDbTransaction tx, PayrollOperationInput input, CancellationToken ct)
    {
        var e = await conn.QuerySingleOrDefaultAsync<ulong?>(new CommandDefinition(
            "SELECT id FROM employees WHERE id = @EmployeeId FOR UPDATE", new { input.EmployeeId }, tx, cancellationToken: ct));
        if (!e.HasValue) throw new PayrollRuleException("Karyawan tidak ditemukan.");
        var attendance = await conn.QuerySingleOrDefaultAsync<ulong?>(new CommandDefinition(@"
            SELECT id FROM employee_attendances WHERE employee_id = @EmployeeId AND period_year = @Year AND period_month = @Month FOR UPDATE",
            new { input.EmployeeId, input.Year, input.Month }, tx, cancellationToken: ct));
        var p = await conn.QuerySingleOrDefaultAsync<PaymentRow>(new CommandDefinition(@"
            SELECT id AS Id, attendance_id AS AttendanceId, status AS Status, gross_pay AS GrossPay,
                net_pay AS NetPay, absence_deduction AS AbsenceDeduction, deduction AS OtherDeduction,
                incentive AS Incentive, total_paid AS TotalPaid, approved_at AS ApprovedAt, payment_date AS PaymentDate
            FROM payrolls WHERE id=@PayrollId AND employee_id=@EmployeeId AND period_year=@Year AND period_month=@Month FOR UPDATE",
            new { input.PayrollId, input.EmployeeId, input.Year, input.Month },tx,cancellationToken:ct));
        if (p is null || !attendance.HasValue || p.AttendanceId != attendance.Value)
            throw new PayrollRuleException("Payroll atau referensi absensi tidak valid.");
        return p;
    }

    private static async Task VerifyDraftSourceAsync(IDbConnection conn, IDbTransaction tx, PayrollOperationInput input, CancellationToken ct)
    {
        var count = await conn.ExecuteScalarAsync<int>(new CommandDefinition(@"
            SELECT COUNT(*) FROM payrolls p JOIN employees e ON e.id = p.employee_id
            JOIN employee_attendances a ON a.id = p.attendance_id
            WHERE p.id = @PayrollId AND e.id = @EmployeeId
                AND (p.user_id <=> e.user_id)
                AND p.base_salary = e.base_salary AND p.meal_rate_per_day = e.meal_rate_per_day
                AND p.transport_allowance = e.monthly_transport_allowance
                AND BINARY p.employee_code_snapshot = BINARY e.employee_code
                AND BINARY p.employee_name_snapshot = BINARY e.full_name
                AND BINARY p.job_title_snapshot = BINARY e.job_title
                AND p.scheduled_days = a.scheduled_days AND p.present_days = a.present_days
                AND p.paid_sick_days = a.paid_sick_days AND p.paid_permission_days = a.paid_permission_days
                AND p.paid_leave_days = a.paid_leave_days AND p.unpaid_permission_days = a.unpaid_permission_days
                AND p.unpaid_absence_days = a.unpaid_absence_days",
            new { input.PayrollId,input.EmployeeId },tx,cancellationToken:ct));
        if (count != 1) throw new PayrollRuleException("Data master atau absensi berubah setelah draft. Batalkan draft dan hitung ulang.");
    }

    private static async Task VerifyIntegrityAsync(IDbConnection conn, IDbTransaction tx, PayrollOperationInput input, PaymentRow p, CancellationToken ct)
    {
        var totals = await conn.QuerySingleAsync<DetailTotals>(new CommandDefinition(@"
            SELECT COUNT(*) AS LineCount,
                COALESCE(SUM(CASE WHEN direction='earning' THEN amount ELSE 0 END),0) AS Earnings,
                COALESCE(SUM(CASE WHEN direction='deduction' THEN amount ELSE 0 END),0) AS Deductions
            FROM payroll_details WHERE payroll_id=@PayrollId",new {input.PayrollId},tx,cancellationToken:ct));
        if (totals.LineCount == 0 || totals.Earnings != p.GrossPay ||
            totals.Deductions != p.AbsenceDeduction+p.OtherDeduction ||
            p.NetPay != totals.Earnings-totals.Deductions || p.NetPay < 0)
            throw new PayrollRuleException("Rincian dan total payroll tidak konsisten. Tinjau draft.");
        var first = new DateTime(input.Year,input.Month,1);
        var last = first.AddMonths(1);
        // Keep the relevant current order states stable while verifying and committing.
        await conn.QueryAsync<ulong>(new CommandDefinition(@"
            SELECT a.id FROM employee_work_assignments a JOIN order_items i ON i.id=a.order_item_id
            JOIN orders o ON o.id=i.order_id WHERE a.employee_id=@EmployeeId
            AND (a.status='assigned' OR (a.status='validated'
                AND (a.payroll_id=@PayrollId OR (a.completed_at>=@Start AND a.completed_at<@End))))
            FOR UPDATE",new {input.PayrollId,input.EmployeeId,Start=first,End=last},tx,cancellationToken:ct));
        var credits = await conn.QuerySingleAsync<CreditTotals>(new CommandDefinition(@"
            SELECT COALESCE(SUM(a.credited_qty*a.unit_incentive_snapshot),0) AS Total,
                COALESCE(SUM(CASE WHEN a.employee_id<>@EmployeeId OR a.status<>'validated'
                    OR a.completed_at IS NULL OR a.completed_at<@Start OR a.completed_at>=@End
                    OR o.status NOT IN ('siap_diambil','selesai')
                    OR a.credited_qty IS NULL OR a.credited_qty<1 OR a.unit_incentive_snapshot IS NULL
                    THEN 1 ELSE 0 END),0) AS InvalidCount
            FROM employee_work_assignments a JOIN order_items i ON i.id=a.order_item_id
            JOIN orders o ON o.id=i.order_id WHERE a.payroll_id=@PayrollId",
            new { input.PayrollId,input.EmployeeId, Start=first, End=last },tx,cancellationToken:ct));
        if(credits.Total != p.Incentive || credits.InvalidCount != 0)
            throw new PayrollRuleException("Snapshot kredit pekerjaan tidak konsisten atau pesanan dibuka kembali. Tinjau penugasan dan draft.");
        var unlinked = await conn.ExecuteScalarAsync<int>(new CommandDefinition(@"
            SELECT COUNT(*) FROM employee_work_assignments WHERE employee_id=@EmployeeId AND status='validated'
            AND payroll_id IS NULL AND completed_at>=@Start AND completed_at<@End",
            new { input.EmployeeId,Start=first,End=last },tx,cancellationToken:ct));
        if(unlinked != 0) throw new PayrollRuleException("Masih ada kredit tervalidasi yang belum masuk payroll.");
        var pending = await conn.ExecuteScalarAsync<int>(new CommandDefinition(@"
            SELECT COUNT(*) FROM (
                SELECT CASE WHEN o.status='siap_diambil' THEN
                    (SELECT MAX(UNIX_TIMESTAMP(l.created_at)) FROM order_status_log l WHERE l.order_id=o.id AND l.status='siap_diambil')
                    ELSE COALESCE(
                    (SELECT MAX(UNIX_TIMESTAMP(l.created_at)) FROM order_status_log l WHERE l.order_id=o.id AND l.status='siap_diambil'),
                    (SELECT MAX(UNIX_TIMESTAMP(l.created_at)) FROM order_status_log l WHERE l.order_id=o.id AND l.status='selesai')) END AS DoneEpoch
                FROM employee_work_assignments a JOIN order_items i ON i.id=a.order_item_id JOIN orders o ON o.id=i.order_id
                WHERE a.employee_id=@EmployeeId AND a.status='assigned' AND o.status IN ('siap_diambil','selesai')
            ) q WHERE q.DoneEpoch IS NULL OR (q.DoneEpoch>=@StartEpoch AND q.DoneEpoch<@EndEpoch)",
            new {input.EmployeeId,StartEpoch=new DateTimeOffset(first,TimeSpan.FromHours(7)).ToUnixTimeSeconds(),
                EndEpoch=new DateTimeOffset(last,TimeSpan.FromHours(7)).ToUnixTimeSeconds()},tx,cancellationToken:ct));
        if(pending != 0) throw new PayrollRuleException("Ada pekerjaan selesai yang belum divalidasi. Kembalikan dan buat ulang draft jika perlu.");
    }

    public async Task ApproveAsync(PayrollOperationInput input, ulong admin, bool development, CancellationToken ct)
    {
        if (!input.Confirm) throw new PayrollRuleException("Konfirmasi persetujuan wajib diisi.");
        PayrollPaymentPolicy.EnsureAllowedPeriod(input.Year,input.Month,AttendancePeriod.Today,development,input.SimulateCurrentPeriod);
        using var conn=_db.CreateConnection(); conn.Open();
        using var tx=conn.BeginTransaction(IsolationLevel.ReadCommitted);
        var p=await LockAsync(conn,tx,input,ct);
        if(p.Status!="draft" || p.TotalPaid!=0 || p.PaymentDate.HasValue)
            throw new PayrollRuleException("Hanya draft yang belum dibayar yang dapat disetujui.");
        await VerifyDraftSourceAsync(conn,tx,input,ct);
        await VerifyIntegrityAsync(conn,tx,input,p,ct);
        var changed=await conn.ExecuteAsync(new CommandDefinition(@"
            UPDATE payrolls SET status='approved', approved_by=@Admin, approved_at=@Now
            WHERE id=@Id AND status='draft' AND total_paid=0",
            new {Id=p.Id,Admin=admin,Now=IncentiveTime.Now},tx,cancellationToken:ct));
        if(changed!=1) throw new PayrollRuleException("Status payroll berubah; muat ulang halaman.");
        tx.Commit();
    }

    public async Task PayAsync(PayrollPaymentInput input, ulong admin, bool development, string? storageKey, CancellationToken ct)
    {
        if(!input.Confirm) throw new PayrollRuleException("Konfirmasi pembayaran wajib diisi.");
        var date=PayrollPaymentPolicy.ValidatePaymentDate(input,AttendancePeriod.Today,development);
        var destination=PayrollPaymentPolicy.MaskDestination(input);
        using var conn=_db.CreateConnection(); conn.Open();
        using var tx=conn.BeginTransaction(IsolationLevel.ReadCommitted);
        var p=await LockAsync(conn,tx,input,ct);
        if(p.Status!="approved" || !p.ApprovedAt.HasValue || p.PaymentDate.HasValue || p.TotalPaid!=0)
            throw new PayrollRuleException("Payroll harus disetujui dan belum dibayar. Pembayaran ganda ditolak.");
        await VerifyIntegrityAsync(conn,tx,input,p,ct);
        var changed=await conn.ExecuteAsync(new CommandDefinition(@"
            UPDATE payrolls SET status='paid', total_paid=net_pay, payment_date=@Date, payment_method=@Method,
                payment_destination_masked=@Destination, payment_proof_path=@Proof, paid_by=@Admin
            WHERE id=@Id AND status='approved' AND total_paid=0 AND payment_date IS NULL",
            new {Id=p.Id,Date=date,input.Method,Destination=destination,Proof=storageKey,Admin=admin},tx,cancellationToken:ct));
        if(changed!=1) throw new PayrollRuleException("Status payroll berubah; pembayaran tidak dicatat.");
        tx.Commit();
    }

    public async Task ReturnDraftAsync(PayrollOperationInput input, CancellationToken ct)
    {
        if(!input.Confirm) throw new PayrollRuleException("Konfirmasi pengembalian draft wajib diisi.");
        using var conn=_db.CreateConnection(); conn.Open();
        using var tx=conn.BeginTransaction(IsolationLevel.ReadCommitted);
        var p=await LockAsync(conn,tx,input,ct);
        if(p.Status!="approved" || p.PaymentDate.HasValue || p.TotalPaid!=0)
            throw new PayrollRuleException("Hanya payroll disetujui yang belum dibayar dapat dikembalikan ke draft.");
        var changed=await conn.ExecuteAsync(new CommandDefinition(@"
            UPDATE payrolls SET status='draft',approved_by=NULL,approved_at=NULL
            WHERE id=@Id AND status='approved' AND total_paid=0 AND payment_date IS NULL",
            new {Id=p.Id},tx,cancellationToken:ct));
        if(changed!=1) throw new PayrollRuleException("Status payroll berubah.");
        tx.Commit();
    }

    public async Task<PayrollProofInfo?> ProofAsync(ulong id, CancellationToken ct)
    {
        using var conn=_db.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<PayrollProofInfo>(new CommandDefinition(@"
            SELECT id AS PayrollId,payment_proof_path AS StorageKey FROM payrolls WHERE id=@Id AND status='paid'",
            new{Id=id},cancellationToken:ct));
    }
}
