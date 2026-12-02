using System.Net;
using Bunit;
using CleanArchitecture.Presentation.UI.Pages;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace CleanArchitecture.UI.Tests;

[Category("Unit")]
public class ResetPasswordPageTests
{
    private static IRenderedComponent<ResetPassword> Open(UiHost host, string query = "?email=a%40example.test&code=abc%2Fdef")
    {
        host.Context.Services.GetRequiredService<NavigationManager>().NavigateTo($"/reset-password{query}");
        return host.Context.Render<ResetPassword>();
    }

    private static void Fill(IRenderedComponent<ResetPassword> cut, string password = "Neu-Passwort1!", string repeat = "Neu-Passwort1!")
    {
        cut.Find("#new-password").Change(password);
        cut.Find("#repeat-password").Change(repeat);
    }

    [Test]
    public async Task Submit_SendsEmailCodeAndPassword_AndShowsSuccessWithLoginLink()
    {
        using var host = new UiHost();
        var cut = Open(host);
        Fill(cut);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => cut.Find("[role=status]"));
        await Assert.That(cut.Find("[role=status]").TextContent).Contains("Passwort geändert. Du kannst dich jetzt anmelden.");
        await Assert.That(cut.Find("a[href$=login]")).IsNotNull();
        var request = host.Auth.ResetRequests.Single();
        await Assert.That(request.Email).IsEqualTo("a@example.test");
        await Assert.That(request.ResetCode).IsEqualTo("abc/def");
        await Assert.That(request.NewPassword).IsEqualTo("Neu-Passwort1!");
        await Assert.That(cut.Markup).DoesNotContain("Neu-Passwort1!");
    }

    [Test]
    public async Task DifferentPasswords_ShowAlert_WithoutApiCall()
    {
        using var host = new UiHost();
        var cut = Open(host);
        Fill(cut, repeat: "anders");

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => cut.Find("[role=alert]"));
        await Assert.That(cut.Find("[role=alert]").TextContent).Contains("Die Passwörter stimmen nicht überein.");
        await Assert.That(host.Auth.Calls).IsEmpty();
    }

    [Test]
    public async Task WeakPassword_ShowsTheServerMessages_AndKeepsTheForm()
    {
        using var host = new UiHost();
        host.Auth.OnResetPassword = _ => throw ApiExceptions.Validation("PasswordTooShort", "Das Passwort ist zu kurz.");
        var cut = Open(host);
        Fill(cut, "x", "x");

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => cut.Find("[role=alert]"));
        await Assert.That(cut.Find("[role=alert]").TextContent).Contains("Das Passwort ist zu kurz.");
        await Assert.That(cut.FindAll("#new-password").Count).IsEqualTo(1);
        await Assert.That(cut.FindAll("a[href$=forgot-password]").Count).IsEqualTo(0);
    }

    [Test]
    public async Task InvalidToken_ShowsExpiredMessage_WithLinkToForgotPassword()
    {
        using var host = new UiHost();
        host.Auth.OnResetPassword = _ => throw ApiExceptions.Validation("InvalidToken", "Invalid token.");
        var cut = Open(host);
        Fill(cut);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => cut.Find("[role=alert]"));
        await Assert.That(cut.Find("[role=alert]").TextContent).Contains("Der Link ist ungültig oder abgelaufen.");
        await Assert.That(cut.Markup).DoesNotContain("Invalid token.");
        await Assert.That(cut.Find("a[href$=forgot-password]")).IsNotNull();
    }

    [Test]
    [Arguments("")]
    [Arguments("?email=a%40example.test")]
    [Arguments("?code=abc")]
    public async Task MissingParameters_ShowError_WithoutApiCall(string query)
    {
        using var host = new UiHost();

        var cut = Open(host, query);

        cut.WaitForAssertion(() => cut.Find("[role=alert]"));
        await Assert.That(cut.Find("[role=alert]").TextContent).Contains("Der Link ist ungültig oder abgelaufen.");
        await Assert.That(cut.Find("a[href$=forgot-password]")).IsNotNull();
        await Assert.That(cut.FindAll("input").Count).IsEqualTo(0);
        await Assert.That(host.Auth.Calls).IsEmpty();
    }

    [Test]
    public async Task UnexpectedError_ShowsGenericMessage_WithoutDetails()
    {
        using var host = new UiHost();
        host.Auth.OnResetPassword = _ => throw new HttpRequestException("secret host");
        var cut = Open(host);
        Fill(cut);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => cut.Find("[role=alert]"));
        await Assert.That(cut.Find("[role=alert]").TextContent).Contains("Etwas ist schiefgegangen");
        await Assert.That(cut.Markup).DoesNotContain("secret");
    }

    [Test]
    public async Task Page_HasHeading_LabelledPasswordFields_AndBusyGuard()
    {
        using var host = new UiHost();
        var gate = new TaskCompletionSource();
        host.Auth.OnResetPassword = _ => gate.Task;
        var cut = Open(host);

        await Assert.That(cut.Find("h1").TextContent).IsEqualTo("Neues Passwort festlegen");
        foreach (var id in new[] { "new-password", "repeat-password" })
        {
            await Assert.That(cut.FindAll($"label[for={id}]").Count).IsEqualTo(1);
            await Assert.That(cut.Find($"#{id}").GetAttribute("autocomplete")).IsEqualTo("new-password");
            await Assert.That(cut.Find($"#{id}").GetAttribute("type")).IsEqualTo("password");
        }

        Fill(cut);
        cut.Find("form").Submit();
        await Assert.That(cut.Find("#reset-button").HasAttribute("disabled")).IsTrue();
        gate.SetResult();
    }

    [Test]
    public async Task EnglishCulture_RendersEnglishTexts()
    {
        using var host = new UiHost("en");
        var cut = Open(host);
        Fill(cut);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => cut.Find("[role=status]"));
        await Assert.That(cut.Find("h1").TextContent).IsEqualTo("Set a new password");
        await Assert.That(cut.Find("[role=status]").TextContent).Contains("Password changed. You can now sign in.");
    }
}
