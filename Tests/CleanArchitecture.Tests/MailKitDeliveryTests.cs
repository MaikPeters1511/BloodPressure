using System.Text.Json;
using CleanArchitecture.Infrastructure.Email;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace CleanArchitecture.Tests;

/// <summary>
/// Versendet eine Bestätigungsmail über MailKit an einen echten SMTP-Server (MailPit im Container) und liest sie über dessen
/// API wieder aus. Das belegt den Versandweg (Verbindung, Absender, Empfänger, Text, dekodierter Link), nicht nur die Link-Logik.
/// </summary>
[Category("Integration")]
public class MailKitDeliveryTests
{
    private const int SmtpPort = 1025;
    private const int ApiPort = 8025;

    private static async Task<IContainer> StartMailPitAsync()
    {
        var container = new ContainerBuilder("axllent/mailpit:v1.33.1")
            .WithPortBinding(SmtpPort, assignRandomHostPort: true)
            .WithPortBinding(ApiPort, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(ApiPort).ForPath("/api/v1/info")))
            .Build();
        await container.StartAsync();
        return container;
    }

    [Test]
    public async Task ConfirmationMail_ReachesTheSmtpServer_WithTheDecodedLink()
    {
        await using var mailpit = await StartMailPitAsync();
        var sender = new MailKitEmailSender(Options.Create(new EmailOptions
        {
            From = "noreply@bloodpressure.test",
            FromName = "Blutdruck-Tagebuch",
            ConfirmationBaseUrl = "https://app.example.test/confirm-email",
            Smtp = new SmtpOptions { Host = mailpit.Hostname, Port = mailpit.GetMappedPublicPort(SmtpPort), Tls = "None" }
        }));

        // MapIdentityApi übergibt den Link HTML-kodiert; der Sender dekodiert ihn und zeigt auf die Blazor-Seite.
        await sender.SendConfirmationLinkAsync(new IdentityUser("user@example.test"), "user@example.test",
            "https://api.example.test/api/auth/confirmEmail?userId=u1&amp;code=abc");

        using var http = new HttpClient { BaseAddress = new Uri($"http://{mailpit.Hostname}:{mailpit.GetMappedPublicPort(ApiPort)}") };
        var list = JsonDocument.Parse(await http.GetStringAsync("/api/v1/messages")).RootElement;
        var id = list.GetProperty("messages")[0].GetProperty("ID").GetString();
        var message = JsonDocument.Parse(await http.GetStringAsync($"/api/v1/message/{id}")).RootElement;

        await Assert.That(list.GetProperty("total").GetInt32()).IsEqualTo(1);
        await Assert.That(message.GetProperty("To")[0].GetProperty("Address").GetString()).IsEqualTo("user@example.test");
        await Assert.That(message.GetProperty("From").GetProperty("Address").GetString()).IsEqualTo("noreply@bloodpressure.test");
        await Assert.That(message.GetProperty("Subject").GetString()).Contains("bestätigen");
        await Assert.That(message.GetProperty("Text").GetString()).Contains("https://app.example.test/confirm-email?userId=u1&code=abc");
    }
}
