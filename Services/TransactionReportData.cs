using System.Data;
using Dapper;
using MyKicksBuddy.Data;
using MyKicksBuddy.Models;

namespace MyKicksBuddy.Services;

public sealed class TransactionReportData
{
    private readonly IDbConnectionFactory _db;
    public TransactionReportData(IDbConnectionFactory db) => _db = db;

    // Use the first confirmed payment with a real timestamp. Never multiply an order
    // by joining several payment rows or fabricate a payment date from created_at.
    public const string PaidOrderJoin = @"
        FROM orders o
        JOIN payments p ON p.id = (
            SELECT p2.id FROM payments p2
            WHERE p2.order_id=o.id AND p2.status='lunas' AND p2.paid_at IS NOT NULL
            ORDER BY p2.paid_at, p2.id LIMIT 1
        )";
    public const string PaidRange = @"o.payment_status='lunas'
        AND p.paid_at >= @Start AND p.paid_at < @End";
    public const string UnpaidRange = @"o.payment_status='belum_bayar'
        AND o.created_at >= @Start AND o.created_at < @End";

    public async Task<TransactionReportModel> LoadAsync(DateTime start, DateTime end, string period, string owner)
    {
        var range = new { Start = start.Date, End = end.Date.AddDays(1) };
        using var conn = _db.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction(IsolationLevel.RepeatableRead);

        var paid = (await conn.QueryAsync<ReportOrderRow>(@"
            SELECT o.id AS Id, o.order_code AS OrderCode, o.created_at AS CreatedAt,
                   p.paid_at AS PaidAt, o.handled_by AS CashierId,
                   COALESCE(u.full_name, 'Kasir tidak tercatat') AS CashierName,
                   p.method AS Method, o.payment_status AS PaymentStatus,
                   o.total AS Total, p.gross_amount AS GrossAmount" +
            PaidOrderJoin + @" LEFT JOIN users u ON u.id=o.handled_by WHERE " + PaidRange,
            range, tx)).ToList();

        var unpaid = (await conn.QueryAsync<ReportOrderRow>(@"
            SELECT o.id AS Id, o.order_code AS OrderCode, o.created_at AS CreatedAt,
                   o.handled_by AS CashierId, COALESCE(u.full_name, 'Kasir tidak tercatat') AS CashierName,
                   COALESCE(p.method,'') AS Method, o.payment_status AS PaymentStatus, o.total AS Total
            FROM orders o LEFT JOIN users u ON u.id=o.handled_by
            LEFT JOIN payments p ON p.id=(SELECT p3.id FROM payments p3 WHERE p3.order_id=o.id ORDER BY p3.id DESC LIMIT 1)
            WHERE " + UnpaidRange, range, tx)).ToList();

        var services = (await conn.QueryAsync<ReportAggregateRow>(@"
            SELECT COALESCE(s.name, 'Layanan tidak tercatat') AS Name,
                   COUNT(DISTINCT o.id) AS Transactions, COALESCE(SUM(oi.subtotal),0) AS Revenue" +
            PaidOrderJoin + @" JOIN order_items oi ON oi.order_id=o.id
            LEFT JOIN services s ON s.id=oi.service_id WHERE " + PaidRange +
            @" GROUP BY oi.service_id, s.name ORDER BY Revenue DESC, Name", range, tx)).ToList();

        var missing = await conn.ExecuteScalarAsync<long>(@"
            SELECT COUNT(*) FROM orders o WHERE o.payment_status='lunas'
            AND NOT EXISTS (SELECT 1 FROM payments p WHERE p.order_id=o.id AND p.status='lunas' AND p.paid_at IS NOT NULL)",
            transaction: tx);
        tx.Commit();

        return new TransactionReportModel
        {
            Start = start.Date, End = end.Date, Period = period, GeneratedAt = DateTime.Now,
            OwnerName = owner,
            Orders = paid.Concat(unpaid).OrderBy(x => x.PaidAt ?? x.CreatedAt).ThenBy(x => x.Id).ToList(),
            Services = new ReportTableModel { FirstColumn = "Layanan", Rows = services },
            Methods = new ReportTableModel
            {
                FirstColumn = "Metode",
                Rows = paid.GroupBy(x => x.MethodLabel).Select(g => new ReportAggregateRow
                { Name = g.Key, Transactions = g.LongCount(), Revenue = g.Sum(x => x.Total) })
                .OrderBy(x => x.Name == "Tunai" ? 0 : 1).ThenBy(x => x.Name).ToList()
            },
            Cashiers = new ReportTableModel
            {
                FirstColumn = "Kasir",
                Rows = paid.GroupBy(x => new { x.CashierId, x.CashierName }).Select(g => new ReportAggregateRow
                { Name = g.Key.CashierName, Transactions = g.LongCount(), Revenue = g.Sum(x => x.Total) })
                .OrderByDescending(x => x.Transactions).ThenBy(x => x.Name).ToList()
            },
            MissingPaymentDates = missing
        };
    }
}
