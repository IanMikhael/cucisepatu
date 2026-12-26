using System.Globalization;
using System.Text.RegularExpressions;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using MyKicksBuddy.Models.Payroll;

namespace MyKicksBuddy.Services;

/// <summary>Read-only monthly recap from the fixed-payroll snapshots on A8.</summary>
public static class FixedPayrollRecapPdf
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("id-ID");
    private static readonly Color Blue = Color.FromRgb(5, 85, 204);
    private static readonly Color Dark = Color.FromRgb(25, 35, 44);
    private static readonly Color Muted = Color.FromRgb(82, 97, 118);
    private static readonly Color Pale = Color.FromRgb(241, 245, 249);
    private static readonly Color Border = Color.FromRgb(218, 225, 234);
    private static readonly Color Green = Color.FromRgb(7, 112, 82);
    private static readonly Color Amber = Color.FromRgb(133, 80, 12);
    private static readonly Color Red = Color.FromRgb(158, 43, 43);

    public static bool IsValidFilter(string? filter) => filter is "all" or "paid" or "unpaid";

    private static string FilterLabel(string filter) => filter switch
    {
        "all" => "Semua",
        "paid" => "Sudah Dibayar",
        "unpaid" => "Belum Dibayar",
        _ => throw new FixedPayrollRuleException("Filter rekap tidak valid.")
    };

    public static string FileName(FixedPayrollIndexModel model)
    {
        if (!IsValidFilter(model.Filter)) throw new FixedPayrollRuleException("Filter rekap tidak valid.");
        return FormattableString.Invariant($"rekap-gaji-tetap-{model.Year:D4}-{model.Month:D2}-{model.Filter}.pdf");
    }

    private static string Clean(string? value) => Regex.Replace(value ?? "", @"[\p{Cc}\p{Cf}\s]+", " ").Trim();
    private static Unit Mm(double value) => Unit.FromMillimeter(value);

    public static byte[] Create(FixedPayrollIndexModel model, bool development, string owner, DateTime generatedAtWib)
    {
        if (!FixedPayrollPeriod.IsValid(model.Year, model.Month) || !IsValidFilter(model.Filter))
            throw new FixedPayrollRuleException("Periode atau filter rekap tidak valid.");

        var recorded = model.Rows.Where(r => r.PayrollId.HasValue).ToList();
        if (recorded.Any(r => r.PayrollId == 0 || r.CashierId == 0 ||
            string.IsNullOrWhiteSpace(r.FullName) || r.SalaryAmount is null ||
            r.SalaryAmount < 1 || r.SalaryAmount > 9_999_999_999L ||
            (!r.IsPaid && !r.IsUnpaid) ||
            (r.IsPaid && (r.PaymentMethod is not ("tunai" or "transfer_bank") || !r.PaymentDate.HasValue)) ||
            (r.IsUnpaid && (r.PaymentMethod is not null || r.PaymentDate.HasValue || r.IsSimulation))) ||
            recorded.Select(r => r.CashierId).Distinct().Count() != recorded.Count ||
            model.Total != model.PaidAmount + model.UnpaidAmount)
            throw new FixedPayrollRuleException("Catatan penggajian tidak konsisten. Rekap belum dapat diterbitkan.");

        var visible = model.Visible.Where(r => r.PayrollId.HasValue).ToList();
        var visibleTotal = visible.Sum(r => (decimal)(r.SalaryAmount ?? 0));
        var simulation = development || recorded.Any(r => r.IsSimulation);
        var period = FixedPayrollPeriod.Label(model.Year, model.Month);
        PayrollSlipPdf.EnsureFonts();
        var document = new Document();
        document.Info.Title = "Rekap Gaji Tetap MyKicksBuddy - " + period;
        document.Info.Author = "MyKicksBuddy";
        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = "Noto Sans";
        normal.Font.Size = Unit.FromPoint(9);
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
        var header = section.Headers.Primary.AddParagraph("MYKICKSBUDDY  |  Penggajian");
        header.Format.Font.Bold = true;
        header.Format.Font.Color = Blue;
        var banner = section.Headers.Primary.AddParagraph(development
            ? "SIMULASI / DEVELOPMENT - Dokumen pengujian"
            : simulation ? "Mengandung catatan pembayaran simulasi" : "RAHASIA - Dokumen internal");
        banner.Format.Font.Size = Unit.FromPoint(8);
        banner.Format.Font.Color = simulation ? Red : Muted;

        var title = section.AddParagraph("REKAP PENGGAJIAN KARYAWAN");
        title.Format.Font.Size = Unit.FromPoint(18);
        title.Format.Font.Bold = true;
        title.Format.SpaceAfter = Unit.FromPoint(4);
        var sub = section.AddParagraph(period + "  |  Filter: " + FilterLabel(model.Filter));
        sub.Format.Font.Color = Blue;
        sub.Format.Font.Bold = true;
        sub.Format.SpaceAfter = Unit.FromPoint(4);
        var issued = section.AddParagraph("Dicetak oleh " + Clean(owner) + "  ·  " +
            generatedAtWib.ToString("dd MMMM yyyy, HH:mm", Culture) + " WIB");
        issued.Format.Font.Color = Muted;
        issued.Format.SpaceAfter = Unit.FromPoint(12);

        Heading(section, "Ringkasan periode");
        var summary = NewTable(section, 84, 90);
        InfoRow(summary, "Total gaji periode (" + (model.PaidCount + model.UnpaidCount) + " catatan)",
            FixedPayrollPeriod.Rupiah(model.Total), Blue);
        InfoRow(summary, "Sudah dibayar (" + model.PaidCount + " kasir)",
            FixedPayrollPeriod.Rupiah(model.PaidAmount), Green);
        InfoRow(summary, "Belum dibayar (" + model.UnpaidCount + " kasir)",
            FixedPayrollPeriod.Rupiah(model.UnpaidAmount), Amber);
        InfoRow(summary, "Jumlah kasir aktif", model.ActiveCount + " kasir", Dark);

        Heading(section, "Rincian gaji tercatat · " + FilterLabel(model.Filter));
        var table = NewTable(section, 53, 37, 34, 25, 25);
        var labels = table.AddRow();
        labels.HeadingFormat = true;
        labels.Shading.Color = Blue;
        CellText(labels[0], "Kasir", true, false, Colors.White);
        CellText(labels[1], "Gaji bulanan", true, true, Colors.White);
        CellText(labels[2], "Status", true, false, Colors.White);
        CellText(labels[3], "Metode", true, false, Colors.White);
        CellText(labels[4], "Tgl. bayar", true, false, Colors.White);
        if (visible.Count == 0)
        {
            var empty = table.AddRow();
            empty[0].MergeRight = 4;
            CellText(empty[0], "Tidak ada catatan gaji yang sesuai dengan periode dan filter.", false, false, Muted);
        }
        foreach (var row in visible)
        {
            var data = table.AddRow();
            CellText(data[0], row.FullName, true);
            if (!row.IsActive)
                CellText(data[0], "Akun nonaktif", false, false, Muted, 8);
            CellText(data[1], FixedPayrollPeriod.Rupiah(row.SalaryAmount!.Value), true, true);
            CellText(data[2], row.IsPaid ? "Sudah Dibayar" : "Belum Dibayar", true, false, row.IsPaid ? Green : Amber);
            if (row.IsSimulation)
                CellText(data[2], "Simulasi", false, false, Red, 8);
            CellText(data[3], row.PaymentMethod == "transfer_bank" ? "Transfer Bank" :
                row.PaymentMethod == "tunai" ? "Tunai" : "-");
            CellText(data[4], row.PaymentDate?.ToString("dd/MM/yyyy", Culture) ?? "-");
        }
        var total = table.AddRow();
        total.Shading.Color = Pale;
        CellText(total[0], "Total ditampilkan", true);
        CellText(total[1], FixedPayrollPeriod.Rupiah(visibleTotal), true, true);
        total[2].MergeRight = 2;
        CellText(total[2], visible.Count + " catatan", true);

        var note = section.AddParagraph(
            "Ringkasan menghitung seluruh gaji tetap yang tercatat dalam periode. Rincian mengikuti filter status. " +
            "Gaji yang belum diproses, gaji belum diatur dan arsip sistem lama tidak termasuk dalam nominal rekap. " +
            $"Belum diproses: {model.ReadyCount}; gaji belum diatur: {model.MissingCount}; arsip lama: {model.LegacyCount}.");
        note.Format.Font.Color = Muted;
        note.Format.Font.Size = Unit.FromPoint(8);
        note.Format.SpaceBefore = Unit.FromPoint(9);
        if (simulation)
        {
            var simNote = section.AddParagraph("Catatan simulasi tidak membuktikan adanya pembayaran atau transfer dana.");
            simNote.Format.Font.Size = Unit.FromPoint(8);
            simNote.Format.Font.Color = Red;
        }

        var footer = section.Footers.Primary.AddParagraph("MyKicksBuddy  |  " + period + "  |  Halaman ");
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

    private static void Heading(Section section, string label)
    {
        var p = section.AddParagraph(label);
        p.Format.Font.Bold = true;
        p.Format.Font.Size = Unit.FromPoint(11);
        p.Format.SpaceBefore = Unit.FromPoint(10);
        p.Format.SpaceAfter = Unit.FromPoint(5);
        p.Format.KeepWithNext = true;
    }

    private static Table NewTable(Section section, params double[] widths)
    {
        var table = section.AddTable();
        table.Rows.LeftIndent = Unit.Zero;
        table.Borders.Width = Unit.FromPoint(0.35);
        table.Borders.Color = Border;
        table.LeftPadding = Mm(2);
        table.RightPadding = Mm(2);
        table.TopPadding = Mm(1.7);
        table.BottomPadding = Mm(1.7);
        foreach (var width in widths) table.AddColumn(Mm(width));
        return table;
    }

    private static void InfoRow(Table table, string label, string value, Color color)
    {
        var row = table.AddRow();
        row[0].Shading.Color = Pale;
        CellText(row[0], label, true, false, Muted);
        CellText(row[1], value, true, true, color);
    }

    private static void CellText(Cell cell, string text, bool bold = false, bool right = false,
        Color? color = null, double size = 9)
    {
        var p = cell.AddParagraph(Clean(text));
        p.Format.Font.Bold = bold;
        p.Format.Font.Color = color ?? Dark;
        p.Format.Font.Size = Unit.FromPoint(size);
        p.Format.Alignment = right ? ParagraphAlignment.Right : ParagraphAlignment.Left;
        p.Format.SpaceAfter = Unit.Zero;
        cell.VerticalAlignment = VerticalAlignment.Center;
    }
}
