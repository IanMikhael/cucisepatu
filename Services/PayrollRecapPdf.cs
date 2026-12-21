using System.Globalization;
using System.Text.RegularExpressions;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using MyKicksBuddy.Models.Payroll;

namespace MyKicksBuddy.Services;

/// <summary>
/// Read-only payroll recap. The period summary and filtered table use the
/// exact same recorded snapshot rows, with no live salary calculation.
/// </summary>
public static class PayrollRecapPdf
{
    private const string FontName = "Noto Sans";
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private static readonly Color Blue = Color.FromRgb(7, 85, 217);
    private static readonly Color Dark = Color.FromRgb(25, 35, 44);
    private static readonly Color Muted = Color.FromRgb(82, 97, 118);
    private static readonly Color Pale = Color.FromRgb(241, 245, 249);
    private static readonly Color Border = Color.FromRgb(218, 225, 234);
    private static readonly Color Green = Color.FromRgb(7, 112, 82);
    private static readonly Color Red = Color.FromRgb(158, 43, 43);
    private static readonly Color Amber = Color.FromRgb(135, 77, 12);

    public static bool IsValidFilter(string? filter) => filter is "all" or "paid" or "unpaid" or "unprocessed";

    public static string FilterLabel(string filter) => filter switch
    {
        "all" => "Semua karyawan",
        "paid" => "Sudah dibayar",
        "unpaid" => "Belum dibayar (draft dan disetujui)",
        "unprocessed" => "Belum diproses",
        _ => throw new PayrollRuleException("Filter status tidak valid.")
    };

    public static string FileName(PayrollIndexModel model)
    {
        if (!IsValidFilter(model.Filter)) throw new PayrollRuleException("Filter status tidak valid.");
        return FormattableString.Invariant($"rekap-penggajian-{model.Year:D4}-{model.Month:D2}-{model.Filter}.pdf");
    }

    // Include all recorded rows in the summary, hence detect any local
    // simulated approval across the full period, even under a status filter.
    public static bool IsSimulation(PayrollIndexModel model, bool development)
    {
        var lastDay = new DateTime(model.Year, model.Month, DateTime.DaysInMonth(model.Year, model.Month));
        return development || model.Recorded.Any(r => r.ApprovedAt.HasValue && r.ApprovedAt.Value.Date <= lastDay);
    }

    public static void Validate(PayrollIndexModel model)
    {
        if (model.Year < 2000 || model.Year > 9999 || model.Month < 1 || model.Month > 12 || !IsValidFilter(model.Filter))
            throw new PayrollRuleException("Periode atau filter status tidak valid.");
        if (model.Employees.Select(r => r.EmployeeId).Distinct().Count() != model.Employees.Count ||
            model.Recorded.Select(r => r.PayrollId).Distinct().Count() != model.Recorded.Count())
            throw new PayrollRuleException("Rekap memuat data ganda. Periksa payroll tersimpan.");
        foreach (var r in model.Employees)
        {
            if (r.EmployeeId == 0 || string.IsNullOrWhiteSpace(r.FullName) || string.IsNullOrWhiteSpace(r.EmployeeCode))
                throw new PayrollRuleException("Identitas karyawan pada rekap tidak lengkap.");
            if (!r.PayrollId.HasValue) continue;
            if (r.PayrollId.Value == 0 || r.Status is not ("draft" or "approved" or "paid"))
                throw new PayrollRuleException("Status payroll tersimpan tidak valid.");
            var components = new decimal?[] { r.BaseSalary, r.MealAllowance, r.TransportAllowance,
                r.Incentive, r.Bonus, r.OvertimePay, r.AbsenceDeduction, r.OtherDeduction, r.NetPay, r.TotalPaid };
            if (components.Any(v => !v.HasValue || v.Value < 0) ||
                r.NetPay != r.BaseSalary + r.AdditionalPay - r.TotalDeduction ||
                (r.Status == "paid" ? r.TotalPaid != r.NetPay : r.TotalPaid != 0) ||
                (r.Status is "approved" or "paid" ? !r.ApprovedAt.HasValue : r.ApprovedAt.HasValue))
                throw new PayrollRuleException("Snapshot nominal atau status payroll tidak konsisten. Rekap belum dapat diterbitkan.");
        }
    }

    public static byte[] Create(PayrollIndexModel model, bool development, DateTime generatedAtWib)
    {
        Validate(model);
        PayrollSlipPdf.EnsureFonts();
        var simulation = IsSimulation(model, development);
        var period = new DateTime(model.Year, model.Month, 1).ToString("MMMM yyyy", IdCulture);
        var recorded = model.Recorded.ToList();
        var visible = model.Visible.ToList();
        var visibleRecorded = visible.Where(r => r.PayrollId.HasValue).ToList();
        var paid = model.Paid.ToList();
        var unpaid = model.Unpaid.ToList();
        var unprocessed = model.Unprocessed.ToList();
        var doc = new Document();
        doc.Info.Title = "Rekap Penggajian MyKicksBuddy - " + period;
        doc.Info.Author = "MyKicksBuddy";
        doc.Info.Subject = "Rekap payroll bulanan";
        var style = doc.Styles[StyleNames.Normal]!;
        style.Font.Name = FontName;
        style.Font.Size = Unit.FromPoint(9);
        style.Font.Color = Dark;
        style.ParagraphFormat.SpaceAfter = Unit.Zero;
        var section = doc.AddSection();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.Orientation = Orientation.Landscape;
        section.PageSetup.LeftMargin = Mm(14);
        section.PageSetup.RightMargin = Mm(14);
        section.PageSetup.TopMargin = Mm(24);
        section.PageSetup.BottomMargin = Mm(17);
        section.PageSetup.HeaderDistance = Mm(9);
        section.PageSetup.FooterDistance = Mm(8);
        // The table is slightly narrower than the 269 mm available so
        // border widths and unit rounding do not push it beyond the page.
        const double contentWidth = 267;
        var header = section.Headers.Primary.AddParagraph("MyKicksBuddy  |  Dokumen internal penggajian");
        header.Format.Font.Bold = true;
        header.Format.Font.Color = Blue;
        var banner = section.Headers.Primary.AddParagraph(simulation
            ? "SIMULASI / DEVELOPMENT - Bukan bukti transfer resmi"
            : "RAHASIA - Hanya untuk pihak berwenang");
        banner.Format.Font.Size = Unit.FromPoint(8);
        banner.Format.Font.Color = simulation ? Red : Muted;
        var footer = section.Footers.Primary.AddParagraph("MyKicksBuddy  |  " + period + "  |  " + FilterLabel(model.Filter) + "  |  Halaman ");
        footer.Format.Font.Size = Unit.FromPoint(8);
        footer.Format.Font.Color = Muted;
        footer.Format.Alignment = ParagraphAlignment.Right;
        footer.AddPageField();

        var title = section.AddParagraph("REKAP PENGGAJIAN KARYAWAN");
        title.Format.Font.Bold = true;
        title.Format.Font.Size = Unit.FromPoint(20);
        title.Format.SpaceAfter = Unit.FromPoint(2);
        var sub = section.AddParagraph(period + "  |  Filter: " + FilterLabel(model.Filter) +
            "  |  Dibuat " + generatedAtWib.ToString("dd/MM/yyyy HH:mm", IdCulture) + " WIB");
        sub.Format.Font.Color = Muted;
        sub.Format.SpaceAfter = Unit.FromPoint(8);

        Heading(section, "Ringkasan seluruh periode");
        var summary = NewTable(section, contentWidth / 4, contentWidth / 4, contentWidth / 4, contentWidth / 4);
        var cards = summary.AddRow();
        SummaryCard(cards[0], "Total gaji bersih periode", Money(model.TotalNet), recorded.Count + " payroll tersimpan", Dark);
        SummaryCard(cards[1], "Sudah dibayar", Money(model.PaidAmount), paid.Count + " karyawan", Green);
        SummaryCard(cards[2], "Belum dibayar", Money(model.UnpaidAmount), unpaid.Count + " payroll; " + unpaid.Count(r => r.Status == "draft") + " draft", Amber);
        SummaryCard(cards[3], "Insentif periode", Money(model.TotalIncentive), "Termasuk dalam tambahan", Blue);

        Heading(section, "Rincian sesuai filter - " + visible.Count + " karyawan");
        // 267 mm total. Insentif is shown separately for information only;
        // it is already part of Tambahan, not added a second time.
        var table = NewTable(section, 44, 30, 15, 26, 26, 24, 26, 26, 26, 24);
        var h = table.AddRow();
        h.HeadingFormat = true;
        h.Shading.Color = Blue;
        var labels = new[] { "Karyawan", "Jabatan", "Hadir", "Gaji pokok", "Tambahan", "Insentif*", "Potongan", "Gaji bersih", "Dibayar", "Status" };
        for (var i = 0; i < labels.Length; i++)
            CellText(h[i], labels[i], bold: true, right: i >= 3 && i <= 8, color: Colors.White, size: 8);

        for (var i = 0; i < visible.Count; i++)
        {
            var r = visible[i];
            var row = table.AddRow();
            if (i % 2 == 1) row.Shading.Color = Pale;
            if (i == visible.Count - 1) row.KeepWith = 1; // keep grand subtotal with the last record
            CellText(row[0], r.FullName, bold: true);
            CellText(row[0], r.EmployeeCode + (r.IsActive ? "" : " | Nonaktif"), color: Muted, size: 7.5);
            CellText(row[1], r.JobTitle);
            CellText(row[2], r.PresentDays.HasValue ? r.PresentDays.Value.ToString(IdCulture) + " hari" : "-");
            var has = r.PayrollId.HasValue;
            CellText(row[3], has ? Money(r.BaseSalary!.Value) : "-", right: true);
            CellText(row[4], has ? Money(r.AdditionalPay) : "-", right: true);
            CellText(row[5], has ? Money(r.Incentive!.Value) : "-", right: true, color: Muted);
            CellText(row[6], has ? Money(r.TotalDeduction) : "-", right: true);
            CellText(row[7], has ? Money(r.NetPay!.Value) : "-", right: true, bold: true);
            CellText(row[8], has ? Money(r.TotalPaid!.Value) : "-", right: true,
                color: r.Status == "paid" ? Green : Muted);
            var label = r.Status switch
            {
                "draft" when has => "Draft",
                "approved" when has => "Belum dibayar",
                "paid" when has => "Sudah dibayar",
                _ => "Belum diproses"
            };
            CellText(row[9], label, bold: true, color: r.Status == "paid" ? Green : has ? Amber : Muted);
        }
        if (visible.Count == 0)
        {
            var empty = table.AddRow();
            empty[0].MergeRight = labels.Length - 1;
            CellText(empty[0], "Tidak ada karyawan/payroll yang sesuai dengan periode dan filter status.", color: Muted);
            empty.KeepWith = 1;
        }
        var total = table.AddRow();
        total.Shading.Color = Color.FromRgb(227, 244, 237);
        total[0].MergeRight = 2;
        CellText(total[0], "Subtotal ditampilkan (" + visibleRecorded.Count + " payroll)", bold: true, color: Green);
        CellText(total[3], Money(visibleRecorded.Sum(r => r.BaseSalary ?? 0)), right: true, bold: true);
        CellText(total[4], Money(visibleRecorded.Sum(r => r.AdditionalPay)), right: true, bold: true);
        CellText(total[5], Money(visibleRecorded.Sum(r => r.Incentive ?? 0)), right: true, bold: true);
        CellText(total[6], Money(visibleRecorded.Sum(r => r.TotalDeduction)), right: true, bold: true);
        CellText(total[7], Money(visibleRecorded.Sum(r => r.NetPay ?? 0)), right: true, bold: true, color: Green);
        CellText(total[8], Money(visibleRecorded.Sum(r => r.TotalPaid ?? 0)), right: true, bold: true, color: Green);
        CellText(total[9], "");

        Note(section, "* Insentif sudah termasuk dalam Tambahan (uang makan, transportasi, insentif, bonus, lembur). Gaji bersih = gaji pokok + tambahan - potongan.");
        Note(section, "Ringkasan mencakup seluruh payroll tersimpan, termasuk draft. Subtotal mengikuti filter tabel. " + unprocessed.Count + " karyawan belum diproses pada periode ini; nominalnya tidak dimasukkan.");
        Note(section, simulation
            ? "Data simulasi. Rekap ini hanya untuk pengujian, bukan bukti pembayaran resmi."
            : "Rekap berdasarkan catatan payroll saat diunduh, bukan bukti transfer bank. Nominal draft masih dapat berubah.");

        var renderer = new PdfDocumentRenderer { Document = doc };
        renderer.RenderDocument();
        using var pdf = renderer.PdfDocument;
        using var stream = new MemoryStream();
        pdf.Save(stream, false);
        return stream.ToArray();
    }

    private static Unit Mm(double value) => Unit.FromMillimeter(value);
    private static string Money(decimal value) => "Rp " + value.ToString(value == decimal.Truncate(value) ? "N0" : "N2", IdCulture);

    private static string Clean(string? value) => Regex.Replace(value ?? "", @"[\p{Cc}\p{Cf}\s]+", " ").Trim();

    private static void Heading(Section section, string value)
    {
        var p = section.AddParagraph(value);
        p.Format.Font.Bold = true;
        p.Format.Font.Size = Unit.FromPoint(11);
        p.Format.SpaceBefore = Unit.FromPoint(7);
        p.Format.SpaceAfter = Unit.FromPoint(4);
        p.Format.KeepWithNext = true;
    }

    private static void Note(Section section, string value)
    {
        var p = section.AddParagraph(value);
        p.Format.Font.Color = Muted;
        p.Format.Font.Size = Unit.FromPoint(8);
        p.Format.SpaceBefore = Unit.FromPoint(4);
    }

    private static Table NewTable(Section section, params double[] widths)
    {
        var table = section.AddTable();
        table.Rows.LeftIndent = Unit.Zero;
        table.Format.SpaceAfter = Unit.Zero;
        table.Borders.Width = Unit.FromPoint(0.35);
        table.Borders.Color = Border;
        table.LeftPadding = Mm(1.4);
        table.RightPadding = Mm(1.4);
        table.TopPadding = Mm(1.7);
        table.BottomPadding = Mm(1.7);
        foreach (var width in widths) table.AddColumn(Mm(width));
        return table;
    }

    private static void CellText(Cell cell, string value, bool bold = false, bool right = false,
        Color? color = null, double size = 8.5)
    {
        var p = cell.AddParagraph(Clean(value));
        p.Format.Font.Name = FontName;
        p.Format.Font.Size = Unit.FromPoint(size);
        p.Format.Font.Bold = bold;
        p.Format.Font.Color = color ?? Dark;
        p.Format.Alignment = right ? ParagraphAlignment.Right : ParagraphAlignment.Left;
        p.Format.SpaceBefore = Unit.Zero;
        p.Format.SpaceAfter = Unit.Zero;
        cell.VerticalAlignment = VerticalAlignment.Center;
    }

    private static void SummaryCard(Cell cell, string label, string amount, string detail, Color color)
    {
        cell.Shading.Color = Pale;
        CellText(cell, label, color: Muted, size: 9);
        CellText(cell, amount, bold: true, color: color, size: 15);
        CellText(cell, detail, color: Muted, size: 8);
    }
}
