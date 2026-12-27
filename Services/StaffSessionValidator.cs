using System.Security.Claims;
using Dapper;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using MyKicksBuddy.Data;
using MyKicksBuddy.Models;

namespace MyKicksBuddy.Services;

public static class StaffSessionValidator
{
    public const string StampClaim = "mkb:staff:stamp";

    // Called only by the staff cookie scheme, never by the customer tracking scheme.
    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        if (principal is null ||
            !ulong.TryParse(principal.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ||
            id == 0)
        {
            await RejectAsync(context);
            return;
        }

        using var conn = context.HttpContext.RequestServices
            .GetRequiredService<IDbConnectionFactory>().CreateConnection();
        var user = await conn.QuerySingleOrDefaultAsync<UserModel>(
            @"SELECT id AS Id, role AS Role, is_active AS IsActive, security_stamp AS SecurityStamp
              FROM users WHERE id = @Id",
            new { Id = id });

        // Legacy staff cookies have no stamp and remain valid only for an unchanged null stamp.
        var stamp = principal.FindFirst(StampClaim)?.Value ?? "";
        if (user is null || !user.IsActive ||
            user.Role is not ("admin" or "kasir") ||
            !principal.IsInRole(user.Role) ||
            !string.Equals(stamp, user.SecurityStamp ?? "", StringComparison.Ordinal))
        {
            await RejectAsync(context);
        }
    }

    private static async Task RejectAsync(CookieValidatePrincipalContext context)
    {
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
