using CleanArchitecture.Application.Tips;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CleanArchitecture.Infrastructure.Insights;

public static class InsightServiceCollectionExtensions
{
    /// <summary>
    /// Mit <c>Llm:Endpoint</c> und <c>Llm:Model</c> spricht der Client mit dem Modell, sonst gilt es als nicht verfügbar.
    /// Aufgerufen wird es ohnehin nur bei <c>Insights:UseModel=true</c>.
    /// </summary>
    public static IHostApplicationBuilder AddInsightGenerator(this IHostApplicationBuilder builder, TimeSpan timeout)
    {
        var endpoint = builder.Configuration["Llm:Endpoint"];
        var model = builder.Configuration["Llm:Model"];
        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(model))
        {
            builder.Services.AddSingleton<IInsightGenerator, UnavailableInsightGenerator>();
            return builder;
        }

        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            throw new InvalidOperationException("Llm__Endpoint muss eine absolute http(s)-Adresse sein, z. B. http://localhost:1234/v1.");
        }

        var options = new LlmOptions(uri, model, builder.Configuration["Llm:ApiKey"]);
        builder.Services.AddSingleton<IInsightGenerator>(_ => new OpenAiInsightGenerator(options, timeout));
        return builder;
    }
}
