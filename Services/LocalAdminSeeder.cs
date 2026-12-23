using Dapper;
using Microsoft.AspNetCore.Identity;
using MyKicksBuddy.Data;
using MyKicksBuddy.Models;

namespace MyKicksBuddy.Services;

public static class LocalAdminSeeder
{
    public static async Task SeedAsync(WebApplication app)
    {
        if (!app.Environment.IsDevelopment()) return;
        var password = app.Configuration["LocalAdmin:Password"];
        if (string.IsNullOrEmpty(password)) return;
        if (password.Length < 16) throw new InvalidOperationException("Password admin lokal harus minimal 16 karakter.");

        using var connection = app.Services.GetRequiredService<IDbConnectionFactory>().CreateConnection();
        const string email = "admin@mykicksbuddy.id";
        var user = await connection.QuerySingleOrDefaultAsync<UserModel>(
            "SELECT id AS Id, role AS Role, password_hash AS PasswordHash FROM users WHERE email = @email", new { email });
        // Provision the empty development seed only; never reset an existing password or promote another role.
        if (user != null && (user.Role != "admin" || !string.IsNullOrEmpty(user.PasswordHash))) return;
        user ??= new UserModel { Role = "admin", Email = email };
        var hash = new PasswordHasher<UserModel>().HashPassword(user, password);
        if (user.Id != 0)
        {
            await connection.ExecuteAsync(
                "UPDATE users SET password_hash = @hash WHERE id = @Id AND role = 'admin' AND (password_hash IS NULL OR password_hash = '')",
                new { hash, user.Id });
        }
        else
        {
            await connection.ExecuteAsync(
                "INSERT INTO users (role, full_name, email, phone, password_hash, is_active) VALUES ('admin', 'Owner MyKicksBuddy', @email, '081200000001', @hash, 1)",
                new { email, hash });
        }
    }
}
