using System.Text.RegularExpressions;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using MyKicksBuddy.Models.Tracking;

namespace MyKicksBuddy.Services;

/// <summary>Read-only receipt rendering. No files or payment changes are persisted.</summary>
public static class CustomerReceiptPdf
{
    private const string FontName = "Noto Sans";
    private static readonly Color Blue = Color.FromRgb(0, 83, 204);
    private static readonly Color Dark = Color.FromRgb(25, 29, 32);
    private static readonly Color Muted = Color.FromRgb(82, 97, 118);
    private static readonly Color Line = Color.FromRgb(218, 225, 234);
    private static readonly Color Pale = Color.FromRgb(243, 246, 249);
    private static readonly Color Green = Color.FromRgb(0, 116, 87);
    private static readonly Color Amber = Color.FromRgb(140, 83, 0);

    public static byte[] Create(CustomerReceiptViewModel receipt)
    {
        var detail = receipt.Detail;
        if (detail.OrderId == 0 || string.IsNullOrWhiteSpace(detail.OrderCode))
            throw new ArgumentException("Identitas resi pesanan belum lengkap.", nameof(receipt));

        // Payroll slip and recap already initialize the process-global resolver.
        // Reuse the same Lazy initializer rather than registering another resolver.
        PayrollSlipPdf.EnsureFonts();
        var document = new Document();
        // No customer name, phone or internal numeric identifier in PDF metadata.
        document.Info.Title = "Resi Pesanan MyKicksBuddy";
        document.Info.Author = "MyKicksBuddy";
        document.Info.Subject = "Rincian pesanan pelanggan";
        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = FontName;
        normal.Font.Size = Unit.FromPoint(10);
        normal.Font.Color = Dark;
        normal.ParagraphFormat.SpaceAfter = Unit.Zero;

        var section = document.AddSection();
        section.PageSetup.PageFormat = PageFormat.A5;
        section.PageSetup.LeftMargin = Mm(12);
        section.PageSetup.RightMargin = Mm(12);
        section.PageSetup.TopMargin = Mm(18);
        section.PageSetup.BottomMargin = Mm(18);
        section.PageSetup.HeaderDistance = Mm(6);
        section.PageSetup.FooterDistance = Mm(7);
        var header = section.Headers.Primary.AddParagraph("MYKICKSBUDDY  |  RESI PESANAN");
        header.Format.Font.Name = FontName;
        header.Format.Font.Size = Unit.FromPoint(8);
        header.Format.Font.Bold = true;
        header.Format.Font.Color = Blue;
        var footer = section.Footers.Primary.AddParagraph("Resi " + Clean(detail.OrderCode) + "  |  Halaman ");
        footer.Format.Font.Name = FontName;
        footer.Format.Font.Size = Unit.FromPoint(8);
        footer.Format.Font.Color = Muted;
        footer.Format.Alignment = ParagraphAlignment.Right;
        footer.AddPageField();

        var brand = section.AddParagraph("MYKICKSBUDDY");
        brand.Format.Font.Size = Unit.FromPoint(18);
        brand.Format.Font.Bold = true;
        brand.Format.Alignment = ParagraphAlignment.Center;
        brand.Format.SpaceAfter = Unit.FromPoint(3);
        var location = section.AddParagraph("Cuci & Perawatan Sepatu · Sleman, Yogyakarta");
        location.Format.Font.Size = Unit.FromPoint(9);
        location.Format.Font.Color = Muted;
        location.Format.Alignment = ParagraphAlignment.Center;
        location.Format.SpaceAfter = Unit.FromPoint(8);
        var notice = section.AddParagraph("SIMULASI / DEVELOPMENT — Dokumen pengujian");
        notice.Format.Font.Size = Unit.FromPoint(9);
        notice.Format.Font.Color = Amber;
        notice.Format.Font.Bold = true;
        notice.Format.Alignment = ParagraphAlignment.Center;
        notice.Format.SpaceAfter = Unit.FromPoint(10);

        var identity = NewTable(section, 40, 84);
        Info(identity, "No. Resi", detail.OrderCode);
        Info(identity, "Tanggal", detail.CreatedAtLabel);
        Info(identity, "Kasir", detail.CashierName ?? "Belum tercatat");
        Info(identity, "Pelanggan", detail.CustomerName ?? "Belum tercatat");
        Info(identity, "No. HP", receipt.CustomerPhone);

        Heading(section, "Rincian layanan");
        var items = NewTable(section, 80, 44);
        var heading = items.AddRow();
        heading.HeadingFormat = true;
        heading.Shading.Color = Pale;
        CellText(heading[0], "Layanan / jumlah", bold: true);
        CellText(heading[1], "Subtotal", bold: true, right: true);
        if (detail.Items.Count == 0)
        {
            var row = items.AddRow();
            CellText(row[0], "Rincian layanan belum tersedia", color: Muted);
            CellText(row[1], "-");
        }
        foreach (var item in detail.Items)
        {
            var row = items.AddRow();
            CellText(row[0], $"{item.ServiceName} × {item.Quantity}", bold: true);
            if (!string.IsNullOrWhiteSpace(item.Description))
                CellText(row[0], item.Description!, color: Muted, size: 8);
            if (item.Quantity > 1)
                CellText(row[0], item.QuantityAndPrice, color: Muted, size: 8);
            CellText(row[1], item.SubtotalLabel, right: true);
        }

        Heading(section, "Ringkasan pesanan");
        var totals = NewTable(section, 58, 66);
        var total = totals.AddRow();
        total.Shading.Color = Pale;
        CellText(total[0], "TOTAL", bold: true, size: 12);
        CellText(total[1], detail.TotalLabel, bold: true, right: true, size: 12);
        Info(totals, "Metode pembayaran", detail.PaymentMethodLabel);
        Info(totals, "Status pembayaran", detail.PaymentLabel, detail.IsPaid ? Green : Amber);
        Info(totals, "Status pesanan", detail.StatusLabel);
        if (!string.IsNullOrWhiteSpace(detail.PaymentDeadlineLabel))
            Info(totals, "Batas pembayaran", detail.PaymentDeadlineLabel!);
        Info(totals, detail.PickupLabel, detail.PickupValue);

        var paymentNote = section.AddParagraph(Clean(CustomerReceiptPresentation.PaymentNotice(receipt)));
        paymentNote.Format.Font.Size = Unit.FromPoint(8);
        paymentNote.Format.Font.Color = Muted;
        paymentNote.Format.SpaceBefore = Unit.FromPoint(8);
        if (!detail.IsCancelled && !detail.IsCompleted)
        {
            var pickup = section.AddParagraph("Tunjukkan resi saat mengambil sepatu di toko. Estimasi dapat berubah.");
            pickup.Format.Font.Size = Unit.FromPoint(8);
            pickup.Format.Font.Color = Muted;
            pickup.Format.SpaceBefore = Unit.FromPoint(3);
        }

        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var pdf = renderer.PdfDocument;
        using var stream = new MemoryStream();
        pdf.Save(stream, false);
        return stream.ToArray();
    }

    private static Unit Mm(double n) => Unit.FromMillimeter(n);
    // Remove control/format characters; normal spaces keep the printed values
    // legible and avoid layout control sequences in arbitrary item descriptions.
    private static string Clean(string? value) =>
        Regex.Replace(value ?? "", @"[\p{Cc}\p{Cf}\s]+", " ").Trim();

    private static void Heading(Section section, string label)
    {
        var p = section.AddParagraph(label);
        p.Format.Font.Bold = true;
        p.Format.Font.Size = Unit.FromPoint(11);
        p.Format.SpaceBefore = Unit.FromPoint(9);
        p.Format.SpaceAfter = Unit.FromPoint(4);
        p.Format.KeepWithNext = true;
    }

    private static Table NewTable(Section section, params double[] widths)
    {
        var table = section.AddTable();
        table.Rows.LeftIndent = Unit.Zero;
        table.Format.SpaceAfter = Unit.Zero;
        table.Borders.Width = Unit.FromPoint(0.35);
        table.Borders.Color = Line;
        table.LeftPadding = Mm(2);
        table.RightPadding = Mm(2);
        table.TopPadding = Mm(1.3);
        table.BottomPadding = Mm(1.3);
        foreach (var width in widths) table.AddColumn(Mm(width));
        return table;
    }

    private static void Info(Table table, string key, string value, Color? valueColor = null)
    {
        var row = table.AddRow();
        CellText(row[0], key, color: Muted);
        CellText(row[1], value, bold: true, right: true, color: valueColor);
    }

    private static void CellText(Cell cell, string text, bool bold = false, bool right = false,
        Color? color = null, double size = 9)
    {
        var p = cell.AddParagraph(Clean(text));
        p.Format.Font.Name = FontName;
        p.Format.Font.Size = Unit.FromPoint(size);
        p.Format.Font.Bold = bold;
        p.Format.Font.Color = color ?? Dark;
        p.Format.Alignment = right ? ParagraphAlignment.Right : ParagraphAlignment.Left;
        p.Format.SpaceBefore = Unit.Zero;
        p.Format.SpaceAfter = Unit.Zero;
        cell.VerticalAlignment = VerticalAlignment.Center;
    }
}
