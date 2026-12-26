using Microsoft.Extensions.DependencyInjection;
using MyKicksBuddy.Repositories;
using MyKicksBuddy.Services;

namespace MyKicksBuddy.Extensions;

public static class PayrollServiceExtensions
{
    public static IServiceCollection AddPayroll(this IServiceCollection services)
    {
        services.AddScoped<EmployeeRepository>();
        services.AddScoped<AttendanceRepository>();
        services.AddScoped<IncentiveRepository>();
        services.AddScoped<PayrollCalculationService>();
        services.AddScoped<PayrollRepository>();
        services.AddScoped<FixedPayrollRepository>();
        services.AddScoped<PayrollPaymentRepository>();
        services.AddSingleton<PayrollProofStore>();
        return services;
    }
}
