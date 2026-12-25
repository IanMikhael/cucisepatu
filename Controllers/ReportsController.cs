using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MyKicksBuddy.Data;
using System.Text;

namespace MyKicksBuddy.Controllers;

[Authorize(Roles = "admin")]
public class ReportsController : Controller
{
    private readonly IDbConnectionFactory db;
    public ReportsController(IDbConnectionFactory db) => this.db = db;
    public async Task<IActionResult> Index(DateTime? from, DateTime? to, string period = "weekly")
    {
        var end = (to ?? DateTime.Today).Date;
        var start = (from ?? (period == "daily" ? end : period == "monthly" ? new DateTime(end.Year,end.Month,1) : end.AddDays(-6))).Date;
        if (start > end || (end-start).TotalDays > 366) return BadRequest("Rentang tanggal tidak valid (maksimal 366 hari).");
        using var connection = db.CreateConnection();
        var range = new { Start = start, End = end.AddDays(1) };
        ViewBag.Start = start; ViewBag.End = end; ViewBag.Period = period;
        ViewBag.Count = await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM orders WHERE payment_status='lunas' AND created_at >= @Start AND created_at < @End",range);
        ViewBag.Revenue = await connection.ExecuteScalarAsync<decimal>("SELECT COALESCE(SUM(total),0) FROM orders WHERE payment_status='lunas' AND created_at >= @Start AND created_at < @End",range);
        ViewBag.Unpaid = await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM orders WHERE payment_status='belum_bayar' AND created_at >= @Start AND created_at < @End",range);
        ViewBag.UnpaidAmount = await connection.ExecuteScalarAsync<decimal>("SELECT COALESCE(SUM(total),0) FROM orders WHERE payment_status='belum_bayar' AND created_at >= @Start AND created_at < @End",range);
        ViewBag.Services = (await connection.QueryAsync<ReportRow>(@"SELECT s.name AS Name, COUNT(oi.id) AS Transactions, COALESCE(SUM(oi.subtotal),0) AS Revenue FROM order_items oi JOIN services s ON s.id=oi.service_id JOIN orders o ON o.id=oi.order_id WHERE o.payment_status='lunas' AND o.created_at >= @Start AND o.created_at < @End GROUP BY s.id,s.name ORDER BY Revenue DESC",range)).ToList();
        ViewBag.Methods = (await connection.QueryAsync<ReportRow>(@"SELECT IF(p.method='qris_toko','QRIS Toko','Tunai') AS Name, COUNT(DISTINCT p.order_id) AS Transactions, COALESCE(SUM(p.gross_amount),0) AS Revenue FROM payments p JOIN orders o ON o.id=p.order_id WHERE p.status='lunas' AND o.created_at >= @Start AND o.created_at < @End GROUP BY p.method",range)).ToList();
        ViewBag.Cashiers = (await connection.QueryAsync<ReportRow>(@"SELECT u.full_name AS Name, COUNT(o.id) AS Transactions, COALESCE(SUM(o.total),0) AS Revenue FROM orders o JOIN users u ON u.id=o.handled_by WHERE o.payment_status='lunas' AND o.created_at >= @Start AND o.created_at < @End GROUP BY u.id,u.full_name ORDER BY Revenue DESC",range)).ToList();
        return View();
    }
    public record ReportRow(string Name, long Transactions, decimal Revenue);

    public async Task<IActionResult> ExportCsv(DateTime? from, DateTime? to)
    {
        var end=(to??DateTime.Today).Date;
        var start=(from??end.AddDays(-6)).Date;
        if(start>end || (end-start).TotalDays>366) return BadRequest("Rentang tanggal tidak valid.");
        using var connection=db.CreateConnection();
        var orders=await connection.QueryAsync<(DateTime CreatedAt,string OrderCode,decimal Total)>(
            "SELECT created_at AS CreatedAt,order_code AS OrderCode,total AS Total FROM orders WHERE payment_status='lunas' AND created_at>=@Start AND created_at<@End ORDER BY created_at,id",
            new { Start=start,End=end.AddDays(1) });
        var csv=new StringBuilder("Tanggal;Nomor Resi;Pendapatan (Rp)\r\n");
        foreach(var item in orders)
            csv.Append(item.CreatedAt.ToString("yyyy-MM-dd HH:mm")).Append(';').Append('"').Append(item.OrderCode.Replace("\"","\"\"")).Append('"').Append(';').Append(item.Total.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)).Append("\r\n");
        return File(new UTF8Encoding(true).GetPreamble().Concat(new UTF8Encoding(true).GetBytes(csv.ToString())).ToArray(),"text/csv",$"laporan-transaksi-{start:yyyyMMdd}-{end:yyyyMMdd}.csv");
    }
}
