using System.Text.Json;
using MyKicksBuddy.Models;

namespace MyKicksBuddy.Services;

public static class LandingContentValidator
{
    public const int MaxImageBytes = 2 * 1024 * 1024;
    // At most 8 images: hero, 3 before/after pairs, and promo.
    // 8 x 2 MiB base64 plus text and multipart overhead fit under 25 MB.
    public const int MaxPayloadBytes = 25_000_000;
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly string[] Sections = { "hero", "services", "steps", "gallery", "reviews", "location", "promo" };
    private static readonly string[] HeadingSections = { "services", "steps", "gallery", "reviews", "location", "promo" };
    private static readonly HashSet<string> ImageReferences = new(StringComparer.Ordinal) { "fast", "deep", "yellow", "paint" };

    public static bool TryRead(string json, out LandingContent content, out string error)
    {
        content = null!;
        error = "Format konten tidak valid.";
        if (string.IsNullOrWhiteSpace(json) || json.Length > MaxPayloadBytes) return false;

        LandingContent? model;
        try { model = JsonSerializer.Deserialize<LandingContent>(json, JsonOptions); }
        catch (JsonException) { return false; }
        if (model == null) return false;

        if (!ValidText(model.Title, 160) || !ValidText(model.Subtitle, 1000) ||
            !ValidText(model.Cta, 50) || !ValidText(model.Stat1, 100) ||
            !ValidText(model.Stat2, 100) || !ValidText(model.Stat3, 100) ||
            !ValidText(model.Address, 300) || !ValidText(model.Hours, 200) || !ValidText(model.Phone, 80))
        {
            error = "Lengkapi judul, subjudul, teks tombol, statistik dan informasi toko sesuai batas karakter.";
            return false;
        }

        if (model.Order == null || model.Order.Length != Sections.Length ||
            !new HashSet<string>(model.Order, StringComparer.Ordinal).SetEquals(Sections) ||
            model.Enabled == null || model.Enabled.Count != Sections.Length ||
            !Sections.All(model.Enabled.ContainsKey) ||
            model.Headings == null || model.Headings.Count != HeadingSections.Length ||
            !HeadingSections.All(k => model.Headings.TryGetValue(k, out var value) && ValidText(value, 160)))
        {
            error = "Daftar, urutan, atau pengaturan bagian halaman tidak valid.";
            return false;
        }

        if (!TryImage(model.Image, out var image))
        {
            error = "Gambar harus berupa JPG atau PNG yang valid, maksimal 2 MB.";
            return false;
        }

        if (!ValidateDetails(model, out error)) return false;

        model.Title = model.Title.Trim();
        model.Subtitle = model.Subtitle.Trim();
        model.Cta = model.Cta.Trim();
        model.Stat1 = model.Stat1.Trim();
        model.Stat2 = model.Stat2.Trim();
        model.Stat3 = model.Stat3.Trim();
        model.Address = model.Address.Trim();
        model.Hours = model.Hours.Trim();
        model.Phone = model.Phone.Trim();
        foreach (var k in HeadingSections) model.Headings[k] = model.Headings[k].Trim();
        model.Image = image;
        // Publication metadata is never accepted from the browser.
        model.PublishedAt = null;
        model.PublishedBy = null;
        content = model;
        error = "";
        return true;
    }

    private static bool ValidateDetails(LandingContent model, out string error)
    {
        error = "Lengkapi empat langkah layanan dengan judul dan deskripsi.";
        if (model.Steps == null || model.Steps.Count != 4 ||
            model.Steps.Any(x => x == null || !ValidText(x.Title, 100) || !ValidText(x.Description, 500)))
            return false;
        foreach (var step in model.Steps)
        {
            step.Title = step.Title.Trim();
            step.Description = step.Description.Trim();
        }

        error = "Galeri aktif memerlukan minimal satu pasangan foto; maksimal tiga pasangan foto.";
        if (model.Gallery == null || model.Gallery.Count > 3 ||
            (model.Enabled["gallery"] && model.Gallery.Count == 0))
            return false;

        foreach (var pair in model.Gallery)
        {
            error = "Setiap pasangan galeri harus memiliki keterangan dan foto sebelum serta sesudah.";
            if (pair == null || !ValidText(pair.Caption, 160) ||
                !ValidReference(pair.BeforeReference) || !ValidReference(pair.AfterReference))
                return false;
            if (!TryImage(pair.BeforeImage, out var before) || !TryImage(pair.AfterImage, out var after))
            {
                error = "Foto galeri harus berupa JPG atau PNG yang valid, maksimal 2 MB per foto.";
                return false;
            }
            if ((before == null && string.IsNullOrEmpty(pair.BeforeReference)) ||
                (after == null && string.IsNullOrEmpty(pair.AfterReference)))
                return false;
            pair.Caption = pair.Caption.Trim();
            pair.BeforeImage = before;
            pair.AfterImage = after;
            // Once replaced, a prototype fallback is no longer needed.
            if (before != null) pair.BeforeReference = null;
            if (after != null) pair.AfterReference = null;
        }

        error = "Lengkapi tiga testimoni dengan nama, ulasan, serta rating 1 sampai 5.";
        if (model.Reviews == null || model.Reviews.Count != 3 ||
            model.Reviews.Any(x => x == null || !ValidText(x.Name, 100) ||
                !ValidText(x.Quote, 600) || x.Rating < 1 || x.Rating > 5))
            return false;
        foreach (var review in model.Reviews)
        {
            review.Name = review.Name.Trim();
            review.Quote = review.Quote.Trim();
        }

        error = "Isi deskripsi promo sebelum mengaktifkan Promo Musiman.";
        if (model.Promo == null || model.Promo.Description == null || model.Promo.Description.Length > 1000 ||
            (model.Enabled["promo"] && !ValidText(model.Promo.Description, 1000)) ||
            (!string.IsNullOrWhiteSpace(model.Promo.Description) && !ValidText(model.Promo.Description, 1000)))
            return false;
        if (!TryImage(model.Promo.Image, out var promoImage))
        {
            error = "Gambar promo harus berupa JPG atau PNG yang valid, maksimal 2 MB.";
            return false;
        }
        model.Promo.Description = model.Promo.Description.Trim();
        model.Promo.Image = promoImage;
        error = "";
        return true;
    }

    private static bool ValidReference(string? key) =>
        string.IsNullOrEmpty(key) || ImageReferences.Contains(key);

    private static bool ValidText(string? text, int max) =>
        !string.IsNullOrWhiteSpace(text) && text.Length <= max &&
        !text.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t'));

    private static bool TryImage(string? input, out string? normalized)
    {
        normalized = null;
        if (string.IsNullOrWhiteSpace(input)) return true;
        const string png = "data:image/png;base64,";
        const string jpeg = "data:image/jpeg;base64,";
        var prefix = input.StartsWith(png, StringComparison.Ordinal) ? png :
            input.StartsWith(jpeg, StringComparison.Ordinal) ? jpeg : null;
        if (prefix == null || input.Length - prefix.Length > ((MaxImageBytes + 2) / 3) * 4) return false;

        byte[] bytes;
        try { bytes = Convert.FromBase64String(input[prefix.Length..]); }
        catch (FormatException) { return false; }
        if (bytes.Length == 0 || bytes.Length > MaxImageBytes) return false;

        // Restrict embedded images to the expected file signatures; no SVG or arbitrary URL.
        bool signature = prefix == png
            ? bytes.Length >= 33 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) &&
              bytes.AsSpan(12, 4).SequenceEqual(new byte[] { 73, 72, 68, 82 })
            : bytes.Length >= 4 && bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff &&
              bytes[^2] == 0xff && bytes[^1] == 0xd9;
        if (!signature) return false;
        normalized = prefix + Convert.ToBase64String(bytes);
        return true;
    }
}
