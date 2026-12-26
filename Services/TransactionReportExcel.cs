using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using MyKicksBuddy.Models;

namespace MyKicksBuddy.Services;

public static class TransactionReportExcel
{
    private static readonly XNamespace S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace P = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace C = "http://schemas.openxmlformats.org/package/2006/content-types";

    private sealed record Sheet(string Name, List<object?[]> Rows, double[] Widths);
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public static byte[] Create(TransactionReportModel model, IReadOnlySet<string> selected)
    {
        var sheets = new List<Sheet>();
        List<object?[]> StartRows(string title, params object?[] headers) => new()
        {
            new object?[] { title },
            new object?[] { "Periode", model.RangeLabel },
            headers
        };
        void AppendNotes(List<object?[]> rows)
        {
            rows.Add(new object?[] { TransactionReportModel.BasisNote });
            if (model.MissingPaymentDates > 0) rows.Add(new object?[] { "Pesanan lunas tanpa tanggal pelunasan (seluruh data)", model.MissingPaymentDates });
            if (model.AmountMismatches > 0 || model.ServiceTotalMismatch) rows.Add(new object?[] { "Periksa ketidaksesuaian nominal pembayaran atau subtotal layanan." });
        }
        void Recap(string name, ReportTableModel table, string? note = null)
        {
            var rows = StartRows(name, table.FirstColumn, "Transaksi", "Pendapatan (Rp)");
            foreach (var r in table.Rows) rows.Add(new object?[] { r.Name, r.Transactions, r.Revenue });
            rows.Add(new object?[] { "Total", table.TotalTransactions, table.TotalRevenue });
            if (note != null) rows.Add(new object?[] { note });
            AppendNotes(rows);
            sheets.Add(new Sheet(name, rows, new[] { 44d, 24d, 25d }));
        }

        if (selected.Contains("summary"))
        {
            var rows = StartRows("Ringkasan periode", "Indikator", "Nilai");
            rows.Add(new object?[] { "Jumlah transaksi lunas", model.PaidCount });
            rows.Add(new object?[] { "Total pendapatan (Rp)", model.Revenue });
            rows.Add(new object?[] { "Rata-rata per transaksi (Rp)", model.Average });
            rows.Add(new object?[] { "Pesanan belum lunas", model.UnpaidCount });
            rows.Add(new object?[] { "Nominal belum lunas (Rp)", model.UnpaidAmount });
            rows.Add(new object?[] { "Tanggal cetak", model.GeneratedAt.ToString("yyyy-MM-dd HH:mm", Invariant) });
            rows.Add(new object?[] { "Owner", model.OwnerName });
            AppendNotes(rows);
            sheets.Add(new Sheet("Ringkasan", rows, new[] { 55d, 36d }));
        }
        if (selected.Contains("services")) Recap("Rekap Layanan", model.Services, TransactionReportModel.ServiceNote);
        if (selected.Contains("methods")) Recap("Rekap Pembayaran", model.Methods);
        if (selected.Contains("cashiers")) Recap("Rekap Kasir", model.Cashiers);
        if (selected.Contains("orders"))
        {
            var rows = StartRows("Daftar transaksi", "No. Resi", "Tanggal Pesanan", "Tanggal Pelunasan",
                "Kasir", "Metode", "Status Pembayaran", "Nominal (Rp)");
            foreach (var r in model.Orders)
                rows.Add(new object?[] { r.OrderCode, r.CreatedAt.ToString("yyyy-MM-dd HH:mm", Invariant),
                    r.PaidAt?.ToString("yyyy-MM-dd HH:mm", Invariant) ?? "—",
                    r.CashierName, r.MethodLabel, r.PaymentLabel, r.Total });
            AppendNotes(rows);
            sheets.Add(new Sheet("Daftar Transaksi", rows, new[] { 32d, 25d, 25d, 30d, 18d, 22d, 22d }));
        }
        if (sheets.Count == 0) throw new ArgumentException("Pilih minimal satu bagian laporan.");

        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            var types = new XElement(C+"Types",
                new XElement(C+"Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                new XElement(C+"Default", new XAttribute("Extension", "xml"), new XAttribute("ContentType", "application/xml")),
                new XElement(C+"Override", new XAttribute("PartName", "/xl/workbook.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),
                new XElement(C+"Override", new XAttribute("PartName", "/xl/styles.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml")));
            var rootRels = new XElement(P+"Relationships",
                Rel("rId1", "officeDocument", "xl/workbook.xml"));
            var wbRels = new XElement(P+"Relationships");
            var wbSheets = new XElement(S+"sheets");
            for (var i = 0; i < sheets.Count; i++)
            {
                var n = i + 1;
                var id = "rId" + n;
                var name = $"worksheets/sheet{n}.xml";
                types.Add(new XElement(C+"Override", new XAttribute("PartName", "/xl/" + name),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml")));
                wbRels.Add(Rel(id, "worksheet", name));
                wbSheets.Add(new XElement(S+"sheet", new XAttribute("name", sheets[i].Name),
                    new XAttribute("sheetId", n), new XAttribute(R+"id", id)));
                Write(zip, "xl/" + name, Worksheet(sheets[i]));
            }
            wbRels.Add(Rel("rId" + (sheets.Count+1), "styles", "styles.xml"));
            Write(zip, "[Content_Types].xml", types);
            Write(zip, "_rels/.rels", rootRels);
            Write(zip, "xl/workbook.xml", new XElement(S+"workbook", new XAttribute(XNamespace.Xmlns+"r", R.NamespaceName), wbSheets));
            Write(zip, "xl/_rels/workbook.xml.rels", wbRels);
            Write(zip, "xl/styles.xml", Styles());
        }
        return stream.ToArray();
    }

    private static XElement Rel(string id, string kind, string target) =>
        new(P+"Relationship", new XAttribute("Id", id),
            new XAttribute("Type", R.NamespaceName + "/" + kind), new XAttribute("Target", target));

    private static XElement Worksheet(Sheet sheet)
    {
        var cols = new XElement(S+"cols", sheet.Widths.Select((width, i) =>
            new XElement(S+"col", new XAttribute("min", i+1), new XAttribute("max", i+1),
                new XAttribute("width", width.ToString(Invariant)), new XAttribute("customWidth", 1))));
        var data = new XElement(S+"sheetData");
        for (var i = 0; i < sheet.Rows.Count; i++)
        {
            var row = new XElement(S+"row", new XAttribute("r", i+1));
            for (var j = 0; j < sheet.Rows[i].Length; j++)
            {
                var value = sheet.Rows[i][j];
                var reference = ColumnName(j+1) + (i+1).ToString(Invariant);
                var cell = new XElement(S+"c", new XAttribute("r", reference));
                if (value is decimal or long or int)
                {
                    if (value is decimal) cell.Add(new XAttribute("s", 2));
                    cell.Add(new XElement(S+"v", Convert.ToString(value, Invariant)));
                }
                else
                {
                    if (i is 0 or 2) cell.Add(new XAttribute("s", 1));
                    // Inline strings, not formulas: user-entered values cannot become executable formulas.
                    var text = Convert.ToString(value, Invariant) ?? "";
                    text = System.Text.RegularExpressions.Regex.Replace(text, @"[\x00-\x08\x0B\x0C\x0E-\x1F]", "");
                    cell.Add(new XAttribute("t", "inlineStr"),
                        new XElement(S+"is", new XElement(S+"t", new XAttribute(XNamespace.Xml+"space","preserve"), text)));
                }
                row.Add(cell);
            }
            data.Add(row);
        }
        return new XElement(S+"worksheet", cols, data);
    }

    private static string ColumnName(int n)
    {
        var name = "";
        while (n > 0) { n--; name = (char)('A' + n%26) + name; n /= 26; }
        return name;
    }

    private static XElement Styles() => XElement.Parse(@"
        <styleSheet xmlns='http://schemas.openxmlformats.org/spreadsheetml/2006/main'>
          <fonts count='2'><font><sz val='11'/><name val='Calibri'/></font><font><b/><sz val='11'/><name val='Calibri'/></font></fonts>
          <fills count='3'><fill><patternFill patternType='none'/></fill><fill><patternFill patternType='gray125'/></fill><fill><patternFill patternType='solid'><fgColor rgb='FFF3F6F9'/><bgColor indexed='64'/></patternFill></fill></fills>
          <borders count='1'><border><left/><right/><top/><bottom/><diagonal/></border></borders>
          <cellStyleXfs count='1'><xf numFmtId='0' fontId='0' fillId='0' borderId='0'/></cellStyleXfs>
          <cellXfs count='3'><xf numFmtId='0' fontId='0' fillId='0' borderId='0' xfId='0'/><xf numFmtId='0' fontId='1' fillId='2' borderId='0' xfId='0' applyFont='1' applyFill='1'/><xf numFmtId='4' fontId='0' fillId='0' borderId='0' xfId='0' applyNumberFormat='1'/></cellXfs>
          <cellStyles count='1'><cellStyle name='Normal' xfId='0' builtinId='0'/></cellStyles>
        </styleSheet>");

    private static void Write(ZipArchive zip, string path, XElement root)
    {
        using var output = zip.CreateEntry(path, CompressionLevel.Optimal).Open();
        new XDocument(new XDeclaration("1.0", "UTF-8", "yes"), root).Save(output);
    }
}
