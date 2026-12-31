using Microsoft.Extensions.DependencyInjection;
using Project.Infrastructure.Resilience;

namespace Project.Infrastructure;

public static class ProviderHttpClientRegistration
{
    public static void AddProviderHttpClient(this IServiceCollection services, Uri baseAddress)
    {
        services.AddSingleton<ProviderPolicies>();

        services
            .AddHttpClient("Provider", client => client.BaseAddress = baseAddress)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                // An open connection never looks at DNS again, so it is replaced from time to time.
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),

                // The server closes idle connections on its side. This closes them before they fail with "connection reset".
                PooledConnectionIdleTimeout = TimeSpan.FromMinutes(1)
            })
            .AddPolicyHandler((provider, request) => provider.GetRequiredService<ProviderPolicies>().For(request));
    }
}
