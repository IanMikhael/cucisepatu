namespace MyKicksBuddy.Models;

public class ServiceModel
{
    public ulong Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public int EstimatedHours { get; set; } = 24;
    public int? EstimatedDurationDays { get; set; }
    public string? ImageUrl { get; set; }
    public bool IsActive { get; set; } = true;
}
