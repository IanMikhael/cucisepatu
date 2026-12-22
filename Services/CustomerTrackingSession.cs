using System.Globalization;
using System.Security.Claims;

namespace MyKicksBuddy.Services;

public static class CustomerTrackingSession
{
    public const string Scheme = "MkbCustomerTracking";
    public const string Policy = "MkbCustomerTrackingAccess";
    public const string CookieName = ".MyKicksBuddy.CustomerTracking";
    public const string OrderClaim = "mkb:tracking:order";
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);

    // A receipt + phone lookup grants only the selected order in this stage.
    // It is not strong proof of phone ownership or general account access.
    public static ClaimsPrincipal CreatePrincipal(ulong customerId, ulong orderId)
    {
        if (customerId == 0 || orderId == 0)
            throw new ArgumentOutOfRangeException(nameof(customerId), "Invalid tracking grant.");

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, customerId.ToString(CultureInfo.InvariantCulture)),
            new Claim(ClaimTypes.Role, "customer"),
            new Claim(OrderClaim, orderId.ToString(CultureInfo.InvariantCulture))
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme));
    }

    public static bool TryRead(
        ClaimsPrincipal? principal, out ulong customerId, out ulong orderId)
    {
        customerId = 0;
        orderId = 0;
        if (principal is null)
            return false;

        var identities = principal.Identities
            .Where(i => i.IsAuthenticated && i.AuthenticationType == Scheme)
            .Take(2).ToArray();

        if (identities.Length != 1)
            return false;

        var identity = identities[0];
        return identity.HasClaim(ClaimTypes.Role, "customer")
            && ReadId(identity, ClaimTypes.NameIdentifier, out customerId)
            && ReadId(identity, OrderClaim, out orderId);
    }

    private static bool ReadId(ClaimsIdentity identity, string claimType, out ulong id)
    {
        id = 0;
        var values = identity.FindAll(claimType).Take(2).ToArray();
        return values.Length == 1 &&
            ulong.TryParse(values[0].Value, NumberStyles.None, CultureInfo.InvariantCulture, out id)
            && id != 0;
    }
}
