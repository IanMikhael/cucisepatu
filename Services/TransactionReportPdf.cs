using System.Text.RegularExpressions;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using MyKicksBuddy.Models;

namespace MyKicksBuddy.Services;

public static class TransactionReportPdf
{
    private const string FontName = "Noto Sans";
    private static readonly Color Dark = Color.FromRgb(25, 29, 32);
    private static readonly Color Muted = Color.FromRgb(82, 97, 118);
    private static readonly Color Line = Color.FromRgb(218, 225, 234);
    private static readonly Color Pale = Color.FromRgb(243, 246, 249);
    private static string Rp(decimal value) => TransactionReportModel.Rp(value);

    public static byte[] Create(TransactionReportModel model, IReadOnlySet<string> selected, bool development)
    {
        PayrollSlipPdf.EnsureFonts();
        var document = new Document();
        document.Info.Title = "Laporan Transaksi & Pendapatan";
        document.Info.Author = "MyKicksBuddy";
        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = FontName;
        normal.Font.Size = Unit.FromPoint(10);
        normal.Font.Color = Dark;
        normal.ParagraphFormat.SpaceAfter = Unit.Zero;

        var section = document.AddSection();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.LeftMargin = Mm(15);
        section.PageSetup.RightMargin = Mm(15);
        section.PageSetup.TopMargin = Mm(15);
        section.PageSetup.BottomMargin = Mm(15);
        section.PageSetup.FooterDistance = Mm(7);
        var footer = section.Footers.Primary.AddParagraph("MyKicksBuddy  |  Halaman ");
        footer.Format.Font.Size = Unit.FromPoint(8);
        footer.Format.Font.Color = Muted;
        footer.Format.Alignment = ParagraphAlignment.Right;
        footer.AddPageField();

        Heading(section, "LAPORAN TRANSAKSI & PENDAPATAN", 15);
        Small(section, "MyKicksBuddy · Sleman, Yogyakarta");
        Small(section, "Periode: " + model.RangeLabel + " · Dicetak: " + Date(model.GeneratedAt));
        if (development) Small(section, "SIMULASI / DEVELOPMENT — Dokumen pengujian");
        Small(section, TransactionReportModel.BasisNote);
        if (model.MissingPaymentDates > 0)
            Small(section, $"{model.MissingPaymentDates} pesanan lunas tidak memiliki tanggal pelunasan yang valid pada database dan tidak dapat dialokasikan ke periode.");
        if (model.AmountMismatches > 0 || model.ServiceTotalMismatch)
            Small(section, "Terdapat ketidaksesuaian nominal pembayaran atau subtotal layanan. Periksa data sumber.");

        if (selected.Contains("summary"))
        {
            Heading(section, "Ringkasan periode");
            var summary = TableOf(section, 60, 60, 60);
            var row = summary.AddRow();
            row.Shading.Color = Pale;
            CellText(row[0], "Jumlah Transaksi", size: 8);
            CellText(row[0], model.PaidCount + " transaksi", bold: true, size: 11);
            CellText(row[1], "Total Pendapatan", size: 8);
            CellText(row[1], Rp(model.Revenue), bold: true, size: 11);
            CellText(row[2], "Belum Lunas", size: 8);
            CellText(row[2], model.UnpaidCount + " · " + Rp(model.UnpaidAmount), bold: true, size: 10);
            Small(section, "Rata-rata per transaksi: " + Rp(model.Average));
        }
        if (selected.Contains("services"))
        {
            AddRecap(section, "Rekap per Layanan", model.Services);
            Small(section, TransactionReportModel.ServiceNote);
        }
        if (selected.Contains("methods")) AddRecap(section, "Rekap per Metode Pembayaran", model.Methods);
        if (selected.Contains("cashiers")) AddRecap(section, "Rekap per Kasir", model.Cashiers);

        if (selected.Any(x => x != "orders"))
        {
            var known = section.AddParagraph("Mengetahui,");
            known.Format.Alignment = ParagraphAlignment.Right;
            known.Format.Font.Size = Unit.FromPoint(9);
            known.Format.SpaceBefore = Unit.FromPoint(18);
            known.Format.KeepWithNext = true;
            var owner = section.AddParagraph(Clean(model.OwnerName) + " (Owner)");
            owner.Format.Alignment = ParagraphAlignment.Right;
            owner.Format.Font.Bold = true;
            owner.Format.SpaceBefore = Unit.FromPoint(18);
        }

        if (selected.Contains("orders"))
        {
            if (selected.Any(x => x != "orders")) section.AddPageBreak();
            Heading(section, "Lampiran — Daftar Transaksi", 13);
            Small(section, "Periode: " + model.RangeLabel);
            Small(section, "Pesanan lunas berdasarkan tanggal pelunasan; pesanan belum bayar ditampilkan terpisah secara status.");
            var table = TableOf(section, 38, 24, 24, 26, 20, 21, 27);
            AddHeader(table, "No. Resi", "Dibuat", "Dilunasi", "Kasir", "Metode", "Status", "Nominal");
            foreach (var item in model.Orders)
            {
                var row = table.AddRow();
                CellText(row[0], item.OrderCode, size: 8);
                CellText(row[1], ShortDate(item.CreatedAt), size: 8);
                CellText(row[2], item.PaidAt.HasValue ? ShortDate(item.PaidAt.Value) : "—", size: 8);
                CellText(row[3], item.CashierName, size: 8);
                CellText(row[4], item.MethodLabel, size: 8);
                CellText(row[5], item.PaymentLabel, size: 8);
                CellText(row[6], Rp(item.Total), right: true, size: 8);
            }
            if (model.Orders.Count == 0)
            {
                var row = table.AddRow();
                row[0].MergeRight = 6;
                CellText(row[0], "Belum ada transaksi pada periode ini.", size: 8);
            }
        }

        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var pdf = renderer.PdfDocument;
        using var stream = new MemoryStream();
        pdf.Save(stream, false);
        return stream.ToArray();
    }

    private static void AddRecap(Section section, string title, ReportTableModel model)
    {
        Heading(section, title);
        var table = TableOf(section, 96, 37, 47);
        AddHeader(table, model.FirstColumn, "Transaksi", "Pendapatan");
        foreach (var item in model.Rows)
        {
            var row = table.AddRow();
            CellText(row[0], item.Name, size: 9);
            CellText(row[1], item.Transactions.ToString(), right: true);
            CellText(row[2], Rp(item.Revenue), right: true);
        }
        if (model.Rows.Count == 0)
        {
            var row = table.AddRow();
            row[0].MergeRight = 2;
            CellText(row[0], "Belum ada transaksi lunas pada periode ini.", size: 9);
        }
        var total = table.AddRow();
        total.Shading.Color = Pale;
        CellText(total[0], "Total", bold: true);
        CellText(total[1], model.TotalTransactions.ToString(), bold: true, right: true);
        CellText(total[2], Rp(model.TotalRevenue), bold: true, right: true);
    }

    private static Unit Mm(double n) => Unit.FromMillimeter(n);
    private static string Date(DateTime d) => d.ToString("d MMM yyyy, HH.mm", TransactionReportModel.Culture);
    private static string ShortDate(DateTime d) => d.ToString("dd/MM/yy HH:mm", TransactionReportModel.Culture);
    private static string Clean(string? s) => Regex.Replace(s ?? "", @"[\p{Cc}\p{Cf}\s]+", " ").Trim();
    private static void Heading(Section s, string text, double size = 11)
    {
        var p = s.AddParagraph(text);
        p.Format.Font.Bold = true;
        p.Format.Font.Size = Unit.FromPoint(size);
        p.Format.SpaceBefore = Unit.FromPoint(8);
        p.Format.SpaceAfter = Unit.FromPoint(4);
        p.Format.KeepWithNext = true;
    }
    private static void Small(Section s, string text)
    {
        var p = s.AddParagraph(Clean(text));
        p.Format.Font.Size = Unit.FromPoint(8);
        p.Format.Font.Color = Muted;
        p.Format.SpaceAfter = Unit.FromPoint(3);
    }
    private static Table TableOf(Section s, params double[] widths)
    {
        var t = s.AddTable();
        t.Rows.LeftIndent = Unit.Zero;
        t.Borders.Width = Unit.FromPoint(0.35);
        t.Borders.Color = Line;
        t.LeftPadding = Mm(2);
        t.RightPadding = Mm(2);
        t.TopPadding = Mm(1.4);
        t.BottomPadding = Mm(1.4);
        foreach (var w in widths) t.AddColumn(Mm(w));
        return t;
    }
    private static void AddHeader(Table t, params string[] headings)
    {
        var row = t.AddRow();
        row.HeadingFormat = true;
        row.Shading.Color = Pale;
        for (var i = 0; i < headings.Length; i++) CellText(row[i], headings[i], bold: true, size: 8);
    }
    private static void CellText(Cell cell, string value, bool bold = false, bool right = false, double size = 9)
    {
        var p = cell.AddParagraph(Clean(value));
        p.Format.Font.Name = FontName;
        p.Format.Font.Size = Unit.FromPoint(size);
        p.Format.Font.Bold = bold;
        p.Format.Alignment = right ? ParagraphAlignment.Right : ParagraphAlignment.Left;
        p.Format.SpaceBefore = Unit.Zero;
        p.Format.SpaceAfter = Unit.Zero;
        cell.VerticalAlignment = VerticalAlignment.Center;
    }
}
