using System.Globalization;
using System.Text.RegularExpressions;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using MyKicksBuddy.Models.Payroll;
using PdfSharp.Fonts;

namespace MyKicksBuddy.Services;

/// <summary>Read-only document rendering from the immutable paid payroll snapshot.</summary>
public static class PayrollSlipPdf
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
    private static readonly Lazy<bool> FontsReady = new(() =>
    {
        // PDF generation is the only PDFsharp consumer in this project.
        GlobalFontSettings.FontResolver = new PayrollFontResolver();
        return true;
    });

    // The slip and recap must share one global PDFsharp font resolver.
    internal static void EnsureFonts() => _ = FontsReady.Value;

    public static string FileName(PayrollRecord p) =>
        FormattableString.Invariant($"slip-gaji-{p.Year:D4}-{p.Month:D2}-{p.Id}.pdf");

    public static bool IsSimulation(PayrollRecord p, bool development)
    {
        // Stage 9 permits approval in the running month only in Development.
        // Its timestamp is stored in WIB. Preserve that indicator even if the
        // local test database is later opened outside Development.
        var lastDay = new DateTime(p.Year, p.Month, DateTime.DaysInMonth(p.Year, p.Month));
        return development || (p.ApprovedAt.HasValue && p.ApprovedAt.Value.Date <= lastDay);
    }

    public static void Validate(PayrollDetailModel model)
    {
        var p = model.Payroll;
        if (p.Status != "paid")
            throw new PayrollRuleException("Slip hanya tersedia untuk payroll yang sudah dibayar.");
        if (p.Id == 0 || p.EmployeeId == 0 || p.Year < 2000 || p.Year > 9999 || p.Month < 1 || p.Month > 12 ||
            string.IsNullOrWhiteSpace(p.FullName) || string.IsNullOrWhiteSpace(p.EmployeeCode) ||
            !p.ApprovedAt.HasValue || !p.PaymentDate.HasValue ||
            p.PaymentMethod is not ("tunai" or "transfer_bank") ||
            p.NetPay < 0 || p.GrossPay < 0 || p.AbsenceDeduction < 0 || p.OtherDeduction < 0 ||
            p.NetPay != p.GrossPay - p.AbsenceDeduction - p.OtherDeduction || p.TotalPaid != p.NetPay ||
            (p.PaymentMethod == "transfer_bank" && string.IsNullOrWhiteSpace(p.PaymentDestinationMasked)))
            throw new PayrollRuleException("Snapshot pembayaran tidak lengkap atau tidak konsisten. Slip belum dapat diterbitkan.");

        if (model.Lines.Count == 0 || model.Lines.Any(l => l.Amount < 0 ||
            l.Direction is not ("earning" or "deduction") || string.IsNullOrWhiteSpace(l.ComponentLabel)) ||
            model.Lines.Where(l => l.Direction == "earning").Sum(l => l.Amount) != p.GrossPay ||
            model.Lines.Where(l => l.Direction == "deduction").Sum(l => l.Amount) != p.AbsenceDeduction + p.OtherDeduction)
            throw new PayrollRuleException("Rincian gaji tersimpan tidak cocok dengan total payroll. Slip belum dapat diterbitkan.");
    }

    public static byte[] Create(PayrollDetailModel model, bool development)
    {
        Validate(model);
        EnsureFonts();
        var p = model.Payroll;
        var simulation = IsSimulation(p, development);
        var period = new DateTime(p.Year, p.Month, 1).ToString("MMMM yyyy", IdCulture);
        var document = new Document();
        document.Info.Title = "Slip Gaji MyKicksBuddy - " + period;
        document.Info.Author = "MyKicksBuddy";
        document.Info.Subject = "Rincian penggajian";
        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = FontName;
        normal.Font.Size = Unit.FromPoint(9);
        normal.Font.Color = Dark;
        normal.ParagraphFormat.SpaceAfter = Unit.Zero;
        var section = document.AddSection();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.LeftMargin = Mm(16);
        section.PageSetup.RightMargin = Mm(16);
        section.PageSetup.TopMargin = Mm(25);
        section.PageSetup.BottomMargin = Mm(19);
        section.PageSetup.HeaderDistance = Mm(9);
        section.PageSetup.FooterDistance = Mm(8);

        // Repeated header and footer keep even multi-page slip documents identifiable.
        var header = section.Headers.Primary.AddParagraph("MyKicksBuddy   |   Dokumen internal penggajian");
        header.Format.Font.Name = FontName;
        header.Format.Font.Bold = true;
        header.Format.Font.Size = Unit.FromPoint(9);
        header.Format.Font.Color = Blue;
        var banner = section.Headers.Primary.AddParagraph(simulation
            ? "SIMULASI / DEVELOPMENT - Bukan bukti transfer resmi"
            : "RAHASIA - Hanya untuk pihak berwenang");
        banner.Format.Font.Size = Unit.FromPoint(8);
        banner.Format.Font.Color = simulation ? Red : Muted;
        var footer = section.Footers.Primary.AddParagraph("MyKicksBuddy  |  " + period + "  |  SLIP-" +
            p.Id.ToString(CultureInfo.InvariantCulture) + "  |  Halaman ");
        footer.Format.Font.Name = FontName;
        footer.Format.Font.Size = Unit.FromPoint(8);
        footer.Format.Font.Color = Muted;
        footer.Format.Alignment = ParagraphAlignment.Right;
        footer.AddPageField();

        var title = section.AddParagraph("SLIP GAJI KARYAWAN");
        title.Format.Font.Size = Unit.FromPoint(20);
        title.Format.Font.Bold = true;
        title.Format.Font.Color = Dark;
        title.Format.SpaceAfter = Unit.FromPoint(2);
        var sub = section.AddParagraph(period + "  |  SLIP-" + p.Id.ToString(CultureInfo.InvariantCulture) + "  |  Sudah dibayar");
        sub.Format.Font.Color = Green;
        sub.Format.Font.Bold = true;
        sub.Format.SpaceAfter = Unit.FromPoint(10);

        var info = NewTable(section, 34, 55, 34, 55);
        InfoRow(info, "Nama karyawan", p.FullName, "Kode karyawan", p.EmployeeCode);
        InfoRow(info, "Jabatan", p.JobTitle, "Periode", period);
        InfoRow(info, "Tanggal bayar", p.PaymentDate!.Value.ToString("dd MMMM yyyy", IdCulture),
            "Metode", p.PaymentMethod == "transfer_bank" ? "Transfer Bank" : "Tunai");
        InfoRow(info, "Disetujui (WIB)", p.ApprovedAt!.Value.ToString("dd/MM/yyyy HH:mm", IdCulture),
            "Tujuan", p.PaymentMethod == "transfer_bank" ? p.PaymentDestinationMasked! : "-");

        Heading(section, "Rekap kehadiran");
        var attendance = NewTable(section, 44.5, 44.5, 44.5, 44.5);
        var a = attendance.AddRow();
        Stat(a[0], "Terjadwal", p.ScheduledDays);
        Stat(a[1], "Hadir", p.PresentDays);
        Stat(a[2], "Sakit dibayar", p.PaidSickDays);
        Stat(a[3], "Izin dibayar", p.PaidPermissionDays);
        a = attendance.AddRow();
        Stat(a[0], "Cuti dibayar", p.PaidLeaveDays);
        Stat(a[1], "Izin tidak dibayar", p.UnpaidPermissionDays);
        Stat(a[2], "Alfa", p.UnpaidAbsenceDays);
        Stat(a[3], "Item tervalidasi", model.CreditedItems, " item");

        Heading(section, "Rincian pendapatan dan potongan");
        var items = NewTable(section, 127, 51);
        var heading = items.AddRow();
        heading.HeadingFormat = true;
        heading.Shading.Color = Blue;
        CellText(heading[0], "Komponen", bold: true, color: Colors.White);
        CellText(heading[1], "Nominal", bold: true, right: true, color: Colors.White);
        foreach (var line in model.Lines)
        {
            var deduction = line.Direction == "deduction";
            var row = items.AddRow();
            CellText(row[0], line.ComponentLabel, bold: true);
            if (line.Quantity.HasValue && line.UnitAmount.HasValue)
                CellText(row[0], line.Quantity.Value.ToString("0.###", IdCulture) + " x " + Money(line.UnitAmount.Value),
                    color: Muted, size: 8);
            if (!string.IsNullOrWhiteSpace(line.Notes))
                CellText(row[0], line.Notes!, color: Muted, size: 8);
            CellText(row[1], (deduction && line.Amount != 0 ? "- " : "") + Money(line.Amount),
                right: true, color: deduction ? Red : Dark);
        }

        Heading(section, "Ringkasan pembayaran");
        var totals = NewTable(section, 127, 51);
        var gross = totals.AddRow();
        gross.KeepWith = 2;
        CellText(gross[0], "Gaji kotor");
        CellText(gross[1], Money(p.GrossPay), right: true);
        var deductions = totals.AddRow();
        CellText(deductions[0], "Total potongan");
        CellText(deductions[1], Money(p.AbsenceDeduction + p.OtherDeduction), right: true, color: Red);
        var net = totals.AddRow();
        net.Shading.Color = Color.FromRgb(227, 244, 237);
        CellText(net[0], "Gaji bersih / tercatat dibayar", bold: true, color: Green, size: 11);
        CellText(net[1], Money(p.TotalPaid), bold: true, right: true, color: Green, size: 11);
        if (!string.IsNullOrWhiteSpace(p.Notes))
        {
            Heading(section, "Catatan periode");
            section.AddParagraph(Clean(p.Notes));
        }
        var note = section.AddParagraph(simulation
            ? "Dokumen simulasi dari database pengujian. Tidak membuktikan adanya transfer dana."
            : "Slip dibuat dari catatan payroll yang tersimpan. Dokumen ini bukan bukti transfer bank.");
        note.Format.Font.Color = Muted;
        note.Format.Font.Size = Unit.FromPoint(8);
        note.Format.SpaceBefore = Unit.FromPoint(8);
        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var pdf = renderer.PdfDocument;
        using var stream = new MemoryStream();
        pdf.Save(stream, false);
        return stream.ToArray();
    }

    private static Unit Mm(double value) => Unit.FromMillimeter(value);
    private static string Money(decimal value) => "Rp " + value.ToString(value == decimal.Truncate(value) ? "N0" : "N2", IdCulture);
    private static string Clean(string value) => Regex.Replace(value, @"[\p{Cc}\p{Cf}\s]+", " ").Trim();

    private static void Heading(Section section, string value)
    {
        var p = section.AddParagraph(value);
        p.Format.Font.Bold = true;
        p.Format.Font.Size = Unit.FromPoint(11);
        p.Format.Font.Color = Dark;
        p.Format.SpaceBefore = Unit.FromPoint(7);
        p.Format.SpaceAfter = Unit.FromPoint(3);
        p.Format.KeepWithNext = true;
    }

    private static Table NewTable(Section section, params double[] widths)
    {
        var table = section.AddTable();
        table.Rows.LeftIndent = Unit.Zero;
        table.Format.SpaceAfter = Unit.Zero;
        table.Borders.Width = Unit.FromPoint(0.35);
        table.Borders.Color = Border;
        table.LeftPadding = Mm(2);
        table.RightPadding = Mm(2);
        table.TopPadding = Mm(1.2);
        table.BottomPadding = Mm(1.2);
        foreach (var width in widths) table.AddColumn(Mm(width));
        return table;
    }

    private static void CellText(Cell cell, string text, bool bold = false, bool right = false,
        Color? color = null, double size = 9)
    {
        var p = cell.AddParagraph(Clean(text ?? ""));
        p.Format.Font.Name = FontName;
        p.Format.Font.Size = Unit.FromPoint(size);
        p.Format.Font.Bold = bold;
        p.Format.Font.Color = color ?? Dark;
        p.Format.Alignment = right ? ParagraphAlignment.Right : ParagraphAlignment.Left;
        p.Format.SpaceBefore = Unit.Zero;
        p.Format.SpaceAfter = Unit.Zero;
        cell.VerticalAlignment = VerticalAlignment.Center;
    }

    private static void InfoRow(Table table, string key1, string value1, string key2, string value2)
    {
        var row = table.AddRow();
        row[0].Shading.Color = Pale;
        row[2].Shading.Color = Pale;
        CellText(row[0], key1, color: Muted, size: 8);
        CellText(row[1], value1, bold: true);
        CellText(row[2], key2, color: Muted, size: 8);
        CellText(row[3], value2, bold: true);
    }

    private static void Stat(Cell cell, string label, int number, string suffix = " hari")
    {
        cell.Shading.Color = Pale;
        CellText(cell, label, color: Muted, size: 8);
        CellText(cell, number.ToString(IdCulture) + suffix, bold: true);
    }

    private sealed class PayrollFontResolver : IFontResolver
    {
        private const string Regular = "NotoSans-Regular";
        private const string Bold = "NotoSans-Bold";
        public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic) =>
            new(isBold ? Bold : Regular, false, isItalic);

        public byte[] GetFont(string faceName)
        {
            if (faceName != Regular && faceName != Bold)
                throw new InvalidOperationException("Font slip tidak terdaftar.");
            using var source = typeof(PayrollSlipPdf).Assembly.GetManifestResourceStream(
                "MyKicksBuddy.PayrollFonts." + faceName + ".ttf")
                ?? throw new InvalidOperationException("Resource font slip tidak tersedia.");
            using var bytes = new MemoryStream();
            source.CopyTo(bytes);
            return bytes.ToArray();
        }
    }
}
