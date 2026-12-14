using CleanArchitecture.Application.Push;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CleanArchitecture.Infrastructure.Push;

public static class PushServiceCollectionExtensions
{
    /// <summary>
    /// Registriert den Web-Push-Sender, wenn <c>Push:WebPush:PrivateKey</c> gesetzt ist. Ohne ihn bleibt es beim
    /// Platzhalter der Anwendungsschicht (ADR 0009).
    /// </summary>
    public static IHostApplicationBuilder AddPushSending(this IHostApplicationBuilder builder)
    {
        var section = builder.Configuration.GetSection("Push:WebPush");
        if (string.IsNullOrWhiteSpace(section["PrivateKey"]))
        {
            return builder;
        }

        var hosts = section.GetSection("AllowedHosts").Get<string[]>();
        var options = new WebPushOptions(
            section["PublicKey"] ?? string.Empty, section["PrivateKey"]!, section["Subject"] ?? string.Empty,
            hosts is { Length: > 0 } ? hosts : WebPushOptions.DefaultAllowedHosts);
        builder.Services.AddSingleton<IPushSender>(services => new WebPushSender(
            WebPushSender.CreateHttpClient(), options, services.GetService<TimeProvider>() ?? TimeProvider.System));

        return builder;
    }
}
