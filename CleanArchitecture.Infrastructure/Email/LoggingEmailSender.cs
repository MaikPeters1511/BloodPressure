using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CleanArchitecture.Infrastructure.Email;

/// <summary>
/// Schreibt Bestätigungslinks ins Log statt sie zu versenden. Nur für lokale Entwicklung und Tests ohne SMTP-Server;
/// in Produktion ist der Start ohne SMTP-Konfiguration nicht möglich (siehe <see cref="EmailServiceCollectionExtensions"/>).
/// Der Link enthält ein Einmal-Token und darf deshalb nicht in produktiven Logs landen.
/// </summary>
public sealed class LoggingEmailSender(ILogger<LoggingEmailSender> logger, IOptions<EmailOptions> options) : IEmailSender<IdentityUser>
{
    public Task SendConfirmationLinkAsync(IdentityUser user, string email, string confirmationLink)
    {
        // Derselbe Link wie in der echten Mail: auf die Blazor-Seite, wenn sie konfiguriert ist, sonst auf die API (HTML-dekodiert).
        var link = MailKitEmailSender.BuildConfirmationLink(confirmationLink, options.Value.ConfirmationBaseUrl);
        logger.LogWarning("E-Mail nicht versendet (kein SMTP-Server konfiguriert). Bestätigungslink für {Email}: {Link}", email, link);
        return Task.CompletedTask;
    }

    public Task SendPasswordResetLinkAsync(IdentityUser user, string email, string resetLink)
    {
        logger.LogWarning("E-Mail nicht versendet (kein SMTP-Server konfiguriert). Link zum Zurücksetzen für {Email}: {Link}", email, resetLink);
        return Task.CompletedTask;
    }

    public Task SendPasswordResetCodeAsync(IdentityUser user, string email, string resetCode)
    {
        // Mit konfigurierter Seite der Link wie in der echten Mail, sonst der Code.
        var page = options.Value.ResolveResetPasswordUrl();
        if (page is not null)
        {
            logger.LogWarning("E-Mail nicht versendet (kein SMTP-Server konfiguriert). Link zum Zurücksetzen für {Email}: {Link}",
                email, MailKitEmailSender.BuildResetLink(email, resetCode, page));
        }
        else
        {
            logger.LogWarning("E-Mail nicht versendet (kein SMTP-Server konfiguriert). Code zum Zurücksetzen für {Email}: {Code}", email, resetCode);
        }

        return Task.CompletedTask;
    }
}
