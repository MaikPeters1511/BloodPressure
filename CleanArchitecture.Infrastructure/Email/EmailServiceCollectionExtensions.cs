using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CleanArchitecture.Infrastructure.Email;

public static class EmailServiceCollectionExtensions
{
    /// <summary>
    /// Registriert den E-Mail-Versand für Identity. Mit <c>Email:Smtp:Host</c> (Umgebungsvariable <c>Email__Smtp__Host</c>)
    /// versendet MailKit die Mails. Ohne Server läuft nur Entwicklung und Test mit einem Log-Sender; in Produktion bricht
    /// der Start ab, weil sich sonst niemand registrieren könnte (die Anmeldung verlangt eine bestätigte Adresse).
    /// </summary>
    public static IHostApplicationBuilder AddEmailSending(this IHostApplicationBuilder builder)
    {
        builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection(EmailOptions.SectionName));

        if (!string.IsNullOrWhiteSpace(builder.Configuration["Email:Smtp:Host"]))
        {
            if (builder.Environment.IsProduction())
            {
                ValidateConfirmationPage(builder.Configuration["Email:ConfirmationBaseUrl"]);
                if (!string.IsNullOrWhiteSpace(builder.Configuration["Email:ResetPasswordBaseUrl"]))
                {
                    ValidateConfirmationPage(builder.Configuration["Email:ResetPasswordBaseUrl"]);
                }
            }

            builder.Services.AddSingleton<IEmailSender<IdentityUser>, MailKitEmailSender>();
        }
        else if (builder.Environment.IsProduction())
        {
            throw new InvalidOperationException(
                "Kein SMTP-Server konfiguriert: Email__Smtp__Host und Email__From setzen (siehe README). "
                + "Ohne E-Mail-Versand kann sich in Produktion niemand registrieren.");
        }
        else
        {
            builder.Services.AddSingleton<IEmailSender<IdentityUser>, LoggingEmailSender>();
        }

        return builder;
    }

    /// <summary>
    /// In Produktion muss der Link der Bestätigungsmail auf die Blazor-Seite zeigen (<c>https</c>, absolute Adresse). Sonst
    /// landet der Nutzer auf der reinen Textantwort der API ohne Weiterleitung, und das Einmal-Token läuft im Klartext durchs Netz.
    /// Die Adresse kommt nur aus der Konfiguration, nie aus der Anfrage.
    /// </summary>
    private static void ValidateConfirmationPage(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            throw new InvalidOperationException(
                "Email__ConfirmationBaseUrl fehlt: Adresse der Seite /confirm-email des Blazor-UI setzen (z. B. https://app.example.org/confirm-email, siehe README).");
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException(
                $"Email__ConfirmationBaseUrl muss eine absolute https-Adresse sein, ist aber \"{url}\".");
        }
    }
}
