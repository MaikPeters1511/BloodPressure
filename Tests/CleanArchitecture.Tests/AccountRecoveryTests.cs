using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CleanArchitecture.Infrastructure.Email;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CleanArchitecture.Tests;

/// <summary>Passwort vergessen und Einladungscode (Spec konto-wiederherstellung-einladung), gegen echte Identity und PostgreSQL.</summary>
[Category("Integration")]
[ClassDataSource<PostgresFixture>(Shared = SharedType.PerTestSession)]
public class AccountRecoveryTests(PostgresFixture postgres)
{
    // Zur Laufzeit erzeugt, kein festes Passwort im Quelltext.
    private static readonly string Password = $"Pw{Guid.NewGuid():N}!aA1";
    private static readonly string NewPassword = $"Neu{Guid.NewGuid():N}!bB2";
    private const string Email = "recover@example.test";

    private async Task<(HttpClient Http, CapturingEmailSender Mails, IAsyncDisposable Disposable)> StartAsync(
        Dictionary<string, string>? settings = null)
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using (var context = PostgresFixture.CreateContext(connectionString))
        {
            await context.Database.MigrateAsync();
        }

        var mails = new CapturingEmailSender();
        var factory = new ApiFactory(connectionString, settings);
        var http = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender<IdentityUser>>();
            services.AddSingleton<IEmailSender<IdentityUser>>(new AutoConfirmingCapture(mails, factory));
        })).CreateClient();
        return (http, mails, factory);
    }

    /// <summary>Bestätigt die Adresse sofort (wie ApiFactory) und merkt sich zusätzlich Reset-Codes.</summary>
    internal sealed class AutoConfirmingCapture(CapturingEmailSender inner, ApiFactory factory) : IEmailSender<IdentityUser>
    {
        public async Task SendConfirmationLinkAsync(IdentityUser user, string email, string confirmationLink)
        {
            using var scope = factory.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            if (await users.FindByIdAsync(user.Id) is { } stored)
            {
                stored.EmailConfirmed = true;
                await users.UpdateAsync(stored);
            }
        }

        public Task SendPasswordResetLinkAsync(IdentityUser user, string email, string resetLink) => Task.CompletedTask;

        public Task SendPasswordResetCodeAsync(IdentityUser user, string email, string resetCode)
            => inner.SendPasswordResetCodeAsync(user, email, resetCode);
    }

    private static async Task<(string Access, string Refresh)> RegisterAndLoginAsync(HttpClient http)
    {
        (await http.PostAsJsonAsync("/api/auth/register", new { email = Email, password = Password })).EnsureSuccessStatusCode();
        var login = await http.PostAsJsonAsync("/api/auth/login", new { email = Email, password = Password });
        login.EnsureSuccessStatusCode();
        var tokens = JsonDocument.Parse(await login.Content.ReadAsStringAsync()).RootElement;
        return (tokens.GetProperty("accessToken").GetString()!, tokens.GetProperty("refreshToken").GetString()!);
    }

    [Test]
    public async Task ResetLink_PointsToTheConfiguredPage_WithEmailAndCode()
    {
        var link = MailKitEmailSender.BuildResetLink("u@example.test", "abc-DEF_123", "https://app.example.test/reset-password");

        await Assert.That(link).IsEqualTo("https://app.example.test/reset-password?email=u@example.test&code=abc-DEF_123");
    }

    [Test]
    public async Task ResetPage_DefaultsToTheConfirmationOrigin()
    {
        var options = new EmailOptions { ConfirmationBaseUrl = "https://app.example.test/confirm-email" };

        await Assert.That(options.ResolveResetPasswordUrl()).IsEqualTo("https://app.example.test/reset-password");
    }

    [Test]
    public async Task ResetPage_ExplicitSettingWins()
    {
        var options = new EmailOptions
        {
            ConfirmationBaseUrl = "https://app.example.test/confirm-email",
            ResetPasswordBaseUrl = "https://other.example.test/neues-passwort"
        };

        await Assert.That(options.ResolveResetPasswordUrl()).IsEqualTo("https://other.example.test/neues-passwort");
    }

    [Test]
    public async Task ForgotPassword_AnswersTheSameForKnownAndUnknownAddresses_AndMailsOnlyKnownOnes()
    {
        var (http, mails, disposable) = await StartAsync();
        await using var _ = disposable;
        await RegisterAndLoginAsync(http);

        var known = await http.PostAsJsonAsync("/api/auth/forgotPassword", new { email = Email });
        var unknown = await http.PostAsJsonAsync("/api/auth/forgotPassword", new { email = "nobody@example.test" });

        await Assert.That(known.StatusCode).IsEqualTo(unknown.StatusCode);
        await Assert.That(await known.Content.ReadAsStringAsync()).IsEqualTo(await unknown.Content.ReadAsStringAsync());
        await Assert.That(mails.ResetCodes.Count).IsEqualTo(1);
        await Assert.That(mails.ResetCodes[0].Email).IsEqualTo(Email);
    }

    [Test]
    public async Task ResetPassword_SetsTheNewPassword_AndEndsOldSessions()
    {
        var (http, mails, disposable) = await StartAsync();
        await using var _ = disposable;
        var (_, refresh) = await RegisterAndLoginAsync(http);
        (await http.PostAsJsonAsync("/api/auth/forgotPassword", new { email = Email })).EnsureSuccessStatusCode();
        var code = System.Net.WebUtility.HtmlDecode(mails.ResetCodes[0].Code);

        var reset = await http.PostAsJsonAsync("/api/auth/resetPassword", new { email = Email, resetCode = code, newPassword = NewPassword });
        var withNew = await http.PostAsJsonAsync("/api/auth/login", new { email = Email, password = NewPassword });
        var withOld = await http.PostAsJsonAsync("/api/auth/login", new { email = Email, password = Password });
        var oldRefresh = await http.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = refresh });

        await Assert.That(reset.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(withNew.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(withOld.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(oldRefresh.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ResetPassword_WithAnInvalidCode_OrAWeakPassword_ChangesNothing()
    {
        var (http, mails, disposable) = await StartAsync();
        await using var _ = disposable;
        await RegisterAndLoginAsync(http);
        (await http.PostAsJsonAsync("/api/auth/forgotPassword", new { email = Email })).EnsureSuccessStatusCode();
        var code = System.Net.WebUtility.HtmlDecode(mails.ResetCodes[0].Code);

        var badCode = await http.PostAsJsonAsync("/api/auth/resetPassword", new { email = Email, resetCode = "ungueltig", newPassword = NewPassword });
        var weak = await http.PostAsJsonAsync("/api/auth/resetPassword", new { email = Email, resetCode = code, newPassword = "kurz" });
        var stillOld = await http.PostAsJsonAsync("/api/auth/login", new { email = Email, password = Password });

        await Assert.That(badCode.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(weak.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await badCode.Content.ReadAsStringAsync()).DoesNotContain("   at ");
        await Assert.That(stillOld.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task ResetPassword_DoesNotSwitchOffTwoFactor()
    {
        var (http, mails, disposable) = await StartAsync();
        await using var _ = disposable;
        var (access, _) = await RegisterAndLoginAsync(http);
        http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", access);
        var status = JsonDocument.Parse(await (await http.PostAsJsonAsync("/api/auth/manage/2fa", new { })).Content.ReadAsStringAsync()).RootElement;
        var key = status.GetProperty("sharedKey").GetString()!;
        (await http.PostAsJsonAsync("/api/auth/manage/2fa", new { enable = true, twoFactorCode = TwoFactorTests.TotpCode(key, DateTimeOffset.UtcNow) })).EnsureSuccessStatusCode();
        http.DefaultRequestHeaders.Authorization = null;
        (await http.PostAsJsonAsync("/api/auth/forgotPassword", new { email = Email })).EnsureSuccessStatusCode();
        var code = System.Net.WebUtility.HtmlDecode(mails.ResetCodes[0].Code);

        (await http.PostAsJsonAsync("/api/auth/resetPassword", new { email = Email, resetCode = code, newPassword = NewPassword })).EnsureSuccessStatusCode();
        var login = await http.PostAsJsonAsync("/api/auth/login", new { email = Email, password = NewPassword });

        await Assert.That(login.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(await login.Content.ReadAsStringAsync()).Contains("RequiresTwoFactor");
    }

    [Test]
    public async Task InviteCode_NotConfigured_RegistrationStaysOpen()
    {
        var (http, _, disposable) = await StartAsync();
        await using var _ = disposable;

        var response = await http.PostAsJsonAsync("/api/auth/register", new { email = Email, password = Password });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task InviteCode_Configured_MissingAndWrongCodesGetTheSameAnswer()
    {
        var (http, _, disposable) = await StartAsync(new Dictionary<string, string> { ["Registration:InviteCode"] = "geheimer-code-123" });
        await using var _ = disposable;

        var missing = await http.PostAsJsonAsync("/api/auth/register", new { email = "a@example.test", password = Password });
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/register") { Content = JsonContent.Create(new { email = "b@example.test", password = Password }) };
        request.Headers.Add("X-Invite-Code", "falsch");
        var wrong = await http.SendAsync(request);
        var missingBody = await missing.Content.ReadAsStringAsync();
        var wrongBody = await wrong.Content.ReadAsStringAsync();

        await Assert.That(missing.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(wrong.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(missingBody).Contains("InviteCodeInvalid");
        // Gleiche Antwort bis auf die traceId, die sich je Anfrage unterscheidet.
        static string Shape(string body)
        {
            var json = JsonDocument.Parse(body).RootElement;
            return $"{json.GetProperty("status")}|{json.GetProperty("title")}|{json.GetProperty("detail")}";
        }

        await Assert.That(Shape(wrongBody)).IsEqualTo(Shape(missingBody));
        await Assert.That(wrongBody).DoesNotContain("geheimer-code-123");
        // Es wurde kein Konto angelegt.
        var login = await http.PostAsJsonAsync("/api/auth/login", new { email = "a@example.test", password = Password });
        await Assert.That(login.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task InviteCode_Configured_RightCodeRegisters()
    {
        var (http, _, disposable) = await StartAsync(new Dictionary<string, string> { ["Registration:InviteCode"] = "geheimer-code-123" });
        await using var _ = disposable;
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/register") { Content = JsonContent.Create(new { email = Email, password = Password }) };
        request.Headers.Add("X-Invite-Code", "geheimer-code-123");

        var response = await http.SendAsync(request);
        var login = await http.PostAsJsonAsync("/api/auth/login", new { email = Email, password = Password });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(login.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }
}
