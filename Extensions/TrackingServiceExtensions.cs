using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using MyKicksBuddy.Repositories;
using MyKicksBuddy.Services;
using System.Threading.RateLimiting;

namespace MyKicksBuddy.Extensions;

public static class TrackingServiceExtensions
{
    public static IServiceCollection AddTracking(
        this IServiceCollection services)
    {
        services.AddScoped<TrackingRepository>();
        services.AddScoped<CustomerPortalRepository>();
        services.AddScoped<TrackingPresentationService>();

        // Independent customer cookie; Program.cs retains its default staff scheme.
        services.AddAuthentication()
            .AddCookie(CustomerTrackingSession.Scheme, options =>
            {
                options.Cookie.Name = CustomerTrackingSession.CookieName;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.IsEssential = true;
                options.Cookie.Path = "/";
                options.ExpireTimeSpan = CustomerTrackingSession.Lifetime;
                options.SlidingExpiration = false;
                options.LoginPath = "/Tracking";
                options.AccessDeniedPath = "/Tracking";
                options.Events.OnRedirectToLogin = RedirectToTracking;
                options.Events.OnRedirectToAccessDenied = RedirectToTracking;
            });

        // Local HTTP development remains usable. Production requires HTTPS cookies.
        services.AddOptions<CookieAuthenticationOptions>(CustomerTrackingSession.Scheme)
            .Configure<IHostEnvironment>((options, environment) =>
            {
                options.Cookie.SecurePolicy = environment.IsDevelopment()
                    ? CookieSecurePolicy.SameAsRequest
                    : CookieSecurePolicy.Always;
            });

        services.AddAuthorization(options =>
            options.AddPolicy(CustomerTrackingSession.Policy, policy =>
            {
                policy.AuthenticationSchemes.Add(CustomerTrackingSession.Scheme);
                policy.RequireAuthenticatedUser();
                policy.RequireAssertion(context =>
                    CustomerTrackingSession.TryRead(context.User, out _, out _));
            }));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode =
                StatusCodes.Status429TooManyRequests;

            options.AddPolicy("TrackingLookup", context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: context.Connection.RemoteIpAddress?
                        .ToString() ?? "unknown",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 8,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    }));

            options.OnRejected = async (context, cancellationToken) =>
            {
                var response = context.HttpContext.Response;

                response.ContentType = "text/plain; charset=utf-8";
                response.Headers.CacheControl = "no-store";

                await response.WriteAsync(
                    "Terlalu banyak percobaan pencarian. Silakan tunggu satu menit.",
                    cancellationToken
                );
            };
        });

        return services;
    }

    private static Task RedirectToTracking(
        Microsoft.AspNetCore.Authentication.RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Redirect(context.Request.PathBase.Add(new PathString("/Tracking")).Value!);
        return Task.CompletedTask;
    }
}
