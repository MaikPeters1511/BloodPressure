using Bunit;
using CleanArchitecture.Presentation.UI.Pages;

namespace CleanArchitecture.UI.Tests;

[Category("Unit")]
public class ForgotPasswordPageTests
{
    private const string Neutral = "Falls ein Konto mit dieser Adresse existiert, haben wir dir eine E-Mail geschickt.";

    [Test]
    public async Task Submit_CallsTheApi_AndShowsTheNeutralStatus()
    {
        using var host = new UiHost();
        var cut = host.Context.Render<ForgotPassword>();
        cut.Find("#email").Change("a@example.test");

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => cut.Find("[role=status]"));
        await Assert.That(cut.Find("[role=status]").TextContent).Contains(Neutral);
        await Assert.That(host.Auth.ForgotPasswordEmails).IsEquivalentTo(new[] { "a@example.test" });
        await Assert.That(cut.FindAll("[role=alert]").Count).IsEqualTo(0);
    }

    [Test]
    public async Task Submit_ForAnyAddress_ShowsTheSameText()
    {
        using var host = new UiHost();
        var cut = host.Context.Render<ForgotPassword>();
        cut.Find("#email").Change("unbekannt@example.test");

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => cut.Find("[role=status]"));
        await Assert.That(cut.Find("[role=status]").TextContent.Trim()).IsEqualTo(Neutral);
    }

    [Test]
    public async Task ServerError_ShowsGenericAlert_WithoutDetails()
    {
        using var host = new UiHost();
        host.Auth.OnForgotPassword = _ => throw new HttpRequestException("secret host");
        var cut = host.Context.Render<ForgotPassword>();
        cut.Find("#email").Change("a@example.test");

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => cut.Find("[role=alert]"));
        await Assert.That(cut.Find("[role=alert]").TextContent).Contains("Etwas ist schiefgegangen");
        await Assert.That(cut.Markup).DoesNotContain("secret");
        await Assert.That(cut.FindAll("[role=status]").Count).IsEqualTo(0);
    }

    [Test]
    public async Task Button_IsDisabledWhileSending()
    {
        using var host = new UiHost();
        var gate = new TaskCompletionSource();
        host.Auth.OnForgotPassword = _ => gate.Task;
        var cut = host.Context.Render<ForgotPassword>();
        cut.Find("#email").Change("a@example.test");

        cut.Find("form").Submit();

        await Assert.That(cut.Find("#send-button").HasAttribute("disabled")).IsTrue();
        gate.SetResult();
    }

    [Test]
    public async Task Page_HasHeading_LabelledInput_AndLinkBack()
    {
        using var host = new UiHost();

        var cut = host.Context.Render<ForgotPassword>();

        await Assert.That(cut.Find("h1").TextContent).IsEqualTo("Passwort vergessen");
        await Assert.That(cut.FindAll("label[for=email]").Count).IsEqualTo(1);
        await Assert.That(cut.Find("#email").GetAttribute("type")).IsEqualTo("email");
        await Assert.That(cut.Find("a[href$=login]")).IsNotNull();
        await Assert.That(host.Auth.Calls).IsEmpty();
    }

    [Test]
    public async Task EnglishCulture_RendersEnglishTexts()
    {
        using var host = new UiHost("en");

        var cut = host.Context.Render<ForgotPassword>();
        cut.Find("#email").Change("a@example.test");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => cut.Find("[role=status]"));
        await Assert.That(cut.Find("h1").TextContent).IsEqualTo("Forgot password");
        await Assert.That(cut.Find("[role=status]").TextContent).Contains("If an account exists for this address, we have sent you an email.");
    }
}
