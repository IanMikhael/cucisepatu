namespace MyKicksBuddy.Models;

public class UserModel
{
    public ulong Id { get; set; }
    public string Role { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string Phone { get; set; } = string.Empty;
    public string? PasswordHash { get; set; }
    public string? SecurityStamp { get; set; }
    public bool IsActive { get; set; }
}
