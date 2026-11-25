using Ijevo.Application.Interfaces;
using Ijevo.Infrastructure.Plaid.Configuration;
using Ijevo.Infrastructure.Plaid.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ijevo.Infrastructure.Plaid;

public static class DependencyInjection
{
    public static IServiceCollection AddPlaidInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("Plaid").Exists()
            ? configuration.GetSection("Plaid")
            : configuration.GetSection("Providers:Plaid");

        services.Configure<PlaidOptions>(section);

        services.AddHttpClient<IPlaidService, PlaidService>((serviceProvider, client) =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        return services;
    }
}
