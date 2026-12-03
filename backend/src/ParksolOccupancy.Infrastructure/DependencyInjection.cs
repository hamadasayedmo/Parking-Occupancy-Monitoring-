using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ParksolOccupancy.Application.Abstractions;
using ParksolOccupancy.Application.Configuration;
using ParksolOccupancy.Domain.Enums;
using ParksolOccupancy.Infrastructure.Parksol;
using ParksolOccupancy.Infrastructure.Persistence;
using ParksolOccupancy.Infrastructure.Services;

namespace ParksolOccupancy.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");

        services.AddDbContext<ParksolOccupancyDbContext>(options =>
            options.UseSqlServer(connectionString));

        services.AddSingleton<IValidateOptions<ParksolOptions>, ParksolOptionsValidator>();
        services.AddOptions<ParksolOptions>()
            .Bind(configuration.GetSection(ParksolOptions.SectionName))
            .ValidateOnStart();

        services.AddOptions<OccupancyOptions>()
            .Bind(configuration.GetSection(OccupancyOptions.SectionName));

        services.AddOptions<AdminAuthOptions>()
            .Bind(configuration.GetSection(AdminAuthOptions.SectionName));

        services.AddHttpClient<HttpParksolApiClient>((sp, client) =>
            {
                var opts = sp.GetRequiredService<IOptionsMonitor<ParksolOptions>>().CurrentValue;
                client.Timeout = TimeSpan.FromSeconds(Math.Clamp(opts.RequestTimeoutSeconds, 2, 300) + 5);
            })
            .ConfigurePrimaryHttpMessageHandler(sp =>
            {
                var optionsMonitor = sp.GetRequiredService<IOptionsMonitor<ParksolOptions>>();
                return new SocketsHttpHandler
                {
                    SslOptions = new System.Net.Security.SslClientAuthenticationOptions
                    {
                        RemoteCertificateValidationCallback = (_, certificate, _, errors) =>
                            ParksolCertificateValidator.IsTrusted(
                                certificate,
                                errors,
                                optionsMonitor.CurrentValue.TrustedServerCertificateSha256 ?? [])
                    }
                };
            });

        services.AddSingleton<MockParksolApiClient>();

        services.AddScoped<IParksolApiClient>(sp =>
        {
            var opts = sp.GetRequiredService<IOptionsMonitor<ParksolOptions>>().CurrentValue;
            return opts.Mode == ParksolDataSourceMode.Real
                ? sp.GetRequiredService<HttpParksolApiClient>()
                : sp.GetRequiredService<MockParksolApiClient>();
        });

        services.AddSingleton<IParksolSynchronizationService, ParksolSynchronizationService>();
        services.AddScoped<IMappingManagementService, MappingManagementService>();
        services.AddScoped<IOccupancyQueryService, OccupancyQueryService>();

        return services;
    }
}
