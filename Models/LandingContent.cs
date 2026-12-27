namespace MyKicksBuddy.Models;

public sealed class LandingContent
{
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string Cta { get; set; } = "";
    public string Stat1 { get; set; } = "";
    public string Stat2 { get; set; } = "";
    public string Stat3 { get; set; } = "";
    public string Address { get; set; } = "";
    public string Hours { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Image { get; set; }
    public string[] Order { get; set; } = Array.Empty<string>();
    public Dictionary<string, bool> Enabled { get; set; } = new();
    public Dictionary<string, string> Headings { get; set; } = new();
    public List<LandingStep> Steps { get; set; } = new();
    public List<LandingGalleryPair> Gallery { get; set; } = new();
    public List<LandingReview> Reviews { get; set; } = new();
    public LandingPromo Promo { get; set; } = new();
    public string? PublishedAt { get; set; }
    public string? PublishedBy { get; set; }
}

public sealed class LandingStep
{
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
}

public sealed class LandingGalleryPair
{
    public string Caption { get; set; } = "";
    public string? BeforeImage { get; set; }
    public string? AfterImage { get; set; }
    // Only the existing, bundled prototype image keys are accepted as fallback.
    public string? BeforeReference { get; set; }
    public string? AfterReference { get; set; }
}

public sealed class LandingReview
{
    public string Name { get; set; } = "";
    public string Quote { get; set; } = "";
    public int Rating { get; set; }
}

public sealed class LandingPromo
{
    public string Description { get; set; } = "";
    public string? Image { get; set; }
}
