using System.Globalization;
using System.Text.RegularExpressions;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using MyKicksBuddy.Models.Payroll;

namespace MyKicksBuddy.Services;

/// <summary>Read-only slip for a paid fixed-monthly-salary snapshot.</summary>
public static class FixedPayrollSlipPdf
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private static readonly Color Blue = Color.FromRgb(5, 85, 204);
    private static readonly Color Dark = Color.FromRgb(25, 35, 44);
    private static readonly Color Muted = Color.FromRgb(82, 97, 118);
    private static readonly Color Pale = Color.FromRgb(241, 245, 249);
    private static readonly Color Border = Color.FromRgb(218, 225, 234);
    private static readonly Color Green = Color.FromRgb(7, 112, 82);
    private static readonly Color Red = Color.FromRgb(158, 43, 43);

    public static string FileName(FixedPayrollPaymentRecord p) =>
        FormattableString.Invariant($"slip-gaji-tetap-{p.Year:D4}-{p.Month:D2}-{p.Id}.pdf");

    private static string Clean(string? value) => Regex.Replace(value ?? "", @"[\p{Cc}\p{Cf}\s]+", " ").Trim();
    private static Unit Mm(double value) => Unit.FromMillimeter(value);

    public static byte[] Create(FixedPayrollPaymentRecord p)
    {
        if (!p.IsPaid || p.Id == 0 || p.CashierId == 0 || p.Year < 2000 || p.Year > 9999 ||
            p.Month < 1 || p.Month > 12 || p.SalaryAmount < 1 || p.SalaryAmount > 9_999_999_999L ||
            string.IsNullOrWhiteSpace(p.FullName) || !p.PaymentDate.HasValue ||
            !p.PaidBy.HasValue || !p.PaidAt.HasValue || p.PaymentMethod is not ("tunai" or "transfer_bank") ||
            (p.PaymentMethod == "transfer_bank" && string.IsNullOrWhiteSpace(p.PaymentDestinationMasked)))
            throw new FixedPayrollRuleException("Catatan pembayaran belum lengkap. Slip tidak dapat diterbitkan.");

        // Share the established, embedded Noto Sans resolver with the legacy PDFs.
        PayrollSlipPdf.EnsureFonts();
        var period = FixedPayrollPeriod.Label(p.Year, p.Month);
        var number = FormattableString.Invariant($"SLIP-FIX-{p.Id:D6}");
        var document = new Document();
        document.Info.Title = "Slip Gaji MyKicksBuddy - " + period;
        document.Info.Author = "MyKicksBuddy";
        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = "Noto Sans";
        normal.Font.Size = Unit.FromPoint(10);
        normal.Font.Color = Dark;
        normal.ParagraphFormat.SpaceAfter = Unit.FromPoint(2);

        var section = document.AddSection();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.LeftMargin = Mm(18);
        section.PageSetup.RightMargin = Mm(18);
        section.PageSetup.TopMargin = Mm(29);
        section.PageSetup.BottomMargin = Mm(20);
        section.PageSetup.HeaderDistance = Mm(10);
        section.PageSetup.FooterDistance = Mm(9);
        var h = section.Headers.Primary.AddParagraph("MYKICKSBUDDY  |  Penggajian");
        h.Format.Font.Bold = true;
        h.Format.Font.Color = Blue;
        var banner = section.Headers.Primary.AddParagraph(p.IsSimulation
            ? "SIMULASI / DEVELOPMENT - Bukan bukti transfer resmi"
            : "RAHASIA - Dokumen internal");
        banner.Format.Font.Size = Unit.FromPoint(8);
        banner.Format.Font.Color = p.IsSimulation ? Red : Muted;

        var title = section.AddParagraph("SLIP GAJI KARYAWAN");
        title.Format.Font.Size = Unit.FromPoint(20);
        title.Format.Font.Bold = true;
        title.Format.SpaceAfter = Unit.FromPoint(4);
        var sub = section.AddParagraph(period + "  |  " + number + "  |  Sudah Dibayar");
        sub.Format.Font.Color = Green;
        sub.Format.Font.Bold = true;
        sub.Format.SpaceAfter = Unit.FromPoint(16);

        var info = TableWithColumns(section);
        AddRow(info, "Nama kasir", p.FullName);
        AddRow(info, "Jabatan", "Kasir");
        AddRow(info, "Periode", period);
        AddRow(info, "Tanggal bayar", p.PaymentDate.Value.ToString("dd MMMM yyyy", IdCulture));
        AddRow(info, "Metode", p.PaymentMethod == "tunai" ? "Tunai" : "Transfer Bank");
        if (p.PaymentMethod == "transfer_bank")
            AddRow(info, "Rekening tujuan", p.PaymentDestinationMasked!);
        AddRow(info, "Dicatat oleh", string.IsNullOrWhiteSpace(p.PaidByName) ?
            "Owner #" + p.PaidBy.Value.ToString(CultureInfo.InvariantCulture) : p.PaidByName!);
        AddRow(info, "Waktu pencatatan (WIB)", p.PaidAt.Value.ToString("dd MMM yyyy, HH:mm", IdCulture));
        AddRow(info, "Bukti pembayaran", string.IsNullOrWhiteSpace(p.PaymentProofPath) ? "Tidak dilampirkan" : "Terlampir pada sistem");

        var label = section.AddParagraph("Rincian gaji tetap");
        label.Format.Font.Size = Unit.FromPoint(12);
        label.Format.Font.Bold = true;
        label.Format.SpaceBefore = Unit.FromPoint(15);
        label.Format.SpaceAfter = Unit.FromPoint(5);
        var amounts = TableWithColumns(section);
        AddRow(amounts, "Gaji pokok bulanan", FixedPayrollPeriod.Rupiah(p.SalaryAmount), right: true);
        var total = amounts.AddRow();
        total.Shading.Color = Color.FromRgb(227, 244, 237);
        CellText(total[0], "Total gaji tercatat dibayar", true, false, Green);
        CellText(total[1], FixedPayrollPeriod.Rupiah(p.SalaryAmount), true, true, Green);

        var note = section.AddParagraph(p.IsSimulation
            ? "Dokumen berasal dari simulasi pengujian. Tidak membuktikan transfer dana."
            : "Gaji tetap bulanan. Slip ini merupakan catatan pembayaran, bukan bukti transfer bank.");
        note.Format.Font.Color = Muted;
        note.Format.Font.Size = Unit.FromPoint(9);
        note.Format.SpaceBefore = Unit.FromPoint(14);
        var footer = section.Footers.Primary.AddParagraph("MyKicksBuddy  |  " + number + "  |  Halaman ");
        footer.Format.Alignment = ParagraphAlignment.Right;
        footer.Format.Font.Size = Unit.FromPoint(8);
        footer.Format.Font.Color = Muted;
        footer.AddPageField();

        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var pdf = renderer.PdfDocument;
        using var stream = new MemoryStream();
        pdf.Save(stream, false);
        return stream.ToArray();
    }

    private static Table TableWithColumns(Section section)
    {
        var table = section.AddTable();
        table.Rows.LeftIndent = Unit.Zero;
        table.Borders.Width = Unit.FromPoint(0.35);
        table.Borders.Color = Border;
        table.LeftPadding = Mm(3);
        table.RightPadding = Mm(3);
        table.TopPadding = Mm(2);
        table.BottomPadding = Mm(2);
        table.AddColumn(Mm(62));
        table.AddColumn(Mm(112));
        return table;
    }

    private static void AddRow(Table table, string label, string value, bool right = false)
    {
        var row = table.AddRow();
        row[0].Shading.Color = Pale;
        CellText(row[0], label, false, false, Muted);
        CellText(row[1], value, true, right, Dark);
    }

    private static void CellText(Cell cell, string value, bool bold, bool right, Color color)
    {
        var paragraph = cell.AddParagraph(Clean(value));
        paragraph.Format.Font.Bold = bold;
        paragraph.Format.Font.Color = color;
        paragraph.Format.Alignment = right ? ParagraphAlignment.Right : ParagraphAlignment.Left;
        paragraph.Format.SpaceAfter = Unit.Zero;
        cell.VerticalAlignment = VerticalAlignment.Center;
    }
}
