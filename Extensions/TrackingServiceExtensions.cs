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
        services.AddScoped<TrackingPresentationService>();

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
}
