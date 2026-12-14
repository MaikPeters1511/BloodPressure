using Microsoft.Extensions.DependencyInjection;
using Refit;

namespace CleanArchitecture.Contracts;

public static class DependencyInjection
{
    /// <summary>
    /// Registriert <see cref="IBloodPressureApi"/> über <c>AddRefitGeneratedClient</c>. Die Basisadresse kommt vom Aufrufer
    /// (aus der Konfiguration, unter Aspire z. B. <c>https+http://api</c> per Service-Discovery). Resilience und
    /// Service-Discovery liefern die <c>ConfigureHttpClientDefaults</c> aus den ServiceDefaults.
    /// Ist ein <see cref="IAccessTokenProvider"/> registriert, wird dessen Token als Bearer-Header gesendet.
    /// </summary>
    public static IHttpClientBuilder AddBloodPressureApiClient(this IServiceCollection services, Uri baseAddress)
    {
        services.AddTransient<BearerTokenHandler>();
        services.AddRefitGeneratedClient<IAuthApi>(ContractsJsonContext.Default).ConfigureHttpClient(c => c.BaseAddress = baseAddress);
        services.AddRefitGeneratedClient<IReminderApi>(ContractsJsonContext.Default)
            .ConfigureHttpClient(c => c.BaseAddress = baseAddress)
            .AddHttpMessageHandler<BearerTokenHandler>();
        services.AddRefitGeneratedClient<ITwoFactorApi>(ContractsJsonContext.Default)
            .ConfigureHttpClient(c => c.BaseAddress = baseAddress)
            .AddHttpMessageHandler<BearerTokenHandler>();
        services.AddRefitGeneratedClient<IProfileApi>(ContractsJsonContext.Default)
            .ConfigureHttpClient(c => c.BaseAddress = baseAddress)
            .AddHttpMessageHandler<BearerTokenHandler>();
        services.AddRefitGeneratedClient<IInsightApi>(ContractsJsonContext.Default)
            .ConfigureHttpClient(c => c.BaseAddress = baseAddress)
            .AddHttpMessageHandler<BearerTokenHandler>();
        services.AddRefitGeneratedClient<IDeviceApi>(ContractsJsonContext.Default)
            .ConfigureHttpClient(c => c.BaseAddress = baseAddress)
            .AddHttpMessageHandler<BearerTokenHandler>();
        services.AddRefitGeneratedClient<INotificationApi>(ContractsJsonContext.Default)
            .ConfigureHttpClient(c => c.BaseAddress = baseAddress)
            .AddHttpMessageHandler<BearerTokenHandler>();
        return services.AddRefitGeneratedClient<IBloodPressureApi>(ContractsJsonContext.Default)
            .ConfigureHttpClient(c => c.BaseAddress = baseAddress)
            .AddHttpMessageHandler<BearerTokenHandler>();
    }
}
