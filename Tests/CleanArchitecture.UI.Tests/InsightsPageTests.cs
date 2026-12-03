using System.Net;
using Bunit;
using CleanArchitecture.Presentation.UI.Components;
using CleanArchitecture.Presentation.UI.Layout;
using CleanArchitecture.Presentation.UI.Pages;

namespace CleanArchitecture.UI.Tests;

[Category("Unit")]
public class InsightsPageTests
{
    private static async Task<(UiHost Host, IRenderedComponent<Insights> Cut)> OpenAsync(Action<FakeInsightApi>? setup = null, string culture = "de")
    {
        var host = new UiHost(culture);
        host.Insights.Enabled = true;
        host.Insights.Granted = true;
        setup?.Invoke(host.Insights);
        await host.SignInAsync();
        var cut = host.Context.Render<Insights>();
        cut.WaitForState(() => cut.FindAll("section[aria-busy=true]").Count == 0);
        return (host, cut);
    }

    [Test]
    public async Task NotSignedIn_RedirectsToLogin()
    {
        using var host = new UiHost();
        host.Context.Render<Insights>();
        await Assert.That(host.CurrentPath).IsEqualTo("/login");
    }

    [Test]
    public async Task FeatureOff_SaysSo_WithoutAButton()
    {
        var (host, cut) = await OpenAsync(api => api.Enabled = false);
        using var _ = host;

        await Assert.That(cut.Find("#insights-off").TextContent).Contains("nicht eingeschaltet");
        await Assert.That(cut.FindAll("#insights-generate").Count).IsEqualTo(0);
    }

    [Test]
    public async Task WithoutConsent_PointsToTheProfile()
    {
        var (host, cut) = await OpenAsync(api => api.Granted = false);
        using var _ = host;

        await Assert.That(cut.Find("#insights-consent-missing a").GetAttribute("href")).IsEqualTo("profile");
        await Assert.That(cut.FindAll("#insights-generate").Count).IsEqualTo(0);
    }

    [Test]
    [Arguments("de")]
    [Arguments("en")]
    public async Task Generate_SendsLanguageAndTimeZone(string culture)
    {
        var (host, cut) = await OpenAsync(culture: culture);
        using var _ = host;

        await cut.Find("#insights-generate").ClickAsync(new());

        var request = host.Insights.Requests.Single();
        await Assert.That(request.Language).IsEqualTo(culture);
        await Assert.That(request.TimeZoneId).IsEqualTo("UTC");
    }

    [Test]
    public async Task Result_ShowsDoctorHintFirst_ObservationsTipsAndDisclaimer()
    {
        var (host, cut) = await OpenAsync();
        using var _ = host;

        await cut.Find("#insights-generate").ClickAsync(new());

        await Assert.That(cut.Find("#insights-doctor[role=alert]").TextContent).Contains("Sprich mit deiner Ärztin.");
        await Assert.That(cut.Markup.IndexOf("insights-doctor", StringComparison.Ordinal))
            .IsLessThan(cut.Markup.IndexOf("insights-tips", StringComparison.Ordinal));
        await Assert.That(cut.Find("#insights-observations").TextContent).Contains("Beobachtung eins");
        await Assert.That(cut.FindAll("#insights-tips li").Count).IsEqualTo(2);
        await Assert.That(cut.Find("#insights-tips li").TextContent).Contains("Weniger Salz");
        await Assert.That(cut.Find("#insights-disclaimer").TextContent).Contains("Keine Diagnose.");
        await Assert.That(cut.Find("#insights-source").TextContent).Contains("ohne KI");
    }

    [Test]
    public async Task WithoutHintAndTips_ShowsNeitherAlertNorList()
    {
        var (host, cut) = await OpenAsync(api => api.Result = api.Result with { DoctorHint = null, Tips = [] });
        using var _ = host;

        await cut.Find("#insights-generate").ClickAsync(new());

        await Assert.That(cut.FindAll("#insights-doctor").Count).IsEqualTo(0);
        await Assert.That(cut.FindAll("#insights-tips").Count).IsEqualTo(0);
        await Assert.That(cut.FindAll("#insights-disclaimer").Count).IsEqualTo(1);
    }

    [Test]
    public async Task ConsentWithdrawnElsewhere_ShowsTheConsentNotice()
    {
        var (host, cut) = await OpenAsync(api => api.GenerateFailWith = ApiExceptions.Create(HttpStatusCode.Forbidden));
        using var _ = host;

        await cut.Find("#insights-generate").ClickAsync(new());

        await Assert.That(cut.FindAll("#insights-consent-missing").Count).IsEqualTo(1);
    }

    [Test]
    public async Task BusyServer_AsksToTryAgainLater()
    {
        var (host, cut) = await OpenAsync(api => api.GenerateFailWith = ApiExceptions.Create(HttpStatusCode.TooManyRequests));
        using var _ = host;

        await cut.Find("#insights-generate").ClickAsync(new());

        await Assert.That(cut.Find("[role=alert]").TextContent).Contains("gleich noch einmal");
    }

    [Test]
    public async Task Failure_ShowsAPlainMessage()
    {
        var (host, cut) = await OpenAsync(api => api.GenerateFailWith = new InvalidOperationException("geheime Details"));
        using var _ = host;

        await cut.Find("#insights-generate").ClickAsync(new());

        await Assert.That(cut.Find("[role=alert]").TextContent).DoesNotContain("geheime");
        await Assert.That(cut.FindAll("#insights-result").Count).IsEqualTo(0);
    }

    [Test]
    public async Task WhileWorking_StatusIsAnnounced_AndCancelStopsTheRequest()
    {
        var (host, cut) = await OpenAsync(api => api.Gate = new TaskCompletionSource());
        using var _ = host;

        var running = cut.Find("#insights-generate").ClickAsync(new());
        cut.WaitForState(() => cut.FindAll("#insights-cancel").Count == 1);
        await Assert.That(cut.Find("#insights-status[role=status]").TextContent).Contains("werden erstellt");

        await cut.Find("#insights-cancel").ClickAsync(new());
        await running;

        cut.WaitForState(() => cut.FindAll("#insights-cancel").Count == 0);
        await Assert.That(cut.Find("#insights-status").TextContent).Contains("Abgebrochen");
        await Assert.That(cut.FindAll("#insights-result").Count).IsEqualTo(0);
        await Assert.That(cut.FindAll("[role=alert]").Count).IsEqualTo(0);
    }
}

[Category("Unit")]
public class InsightsConsentSectionTests
{
    private static async Task<(UiHost Host, IRenderedComponent<InsightsConsentSection> Cut)> OpenAsync(Action<FakeInsightApi>? setup = null)
    {
        var host = new UiHost();
        host.Insights.Enabled = true;
        setup?.Invoke(host.Insights);
        await host.SignInAsync();
        return (host, host.Context.Render<InsightsConsentSection>());
    }

    [Test]
    public async Task FeatureOff_RendersNothing()
    {
        var (host, cut) = await OpenAsync(api => api.Enabled = false);
        using var _ = host;

        await Assert.That(cut.Markup.Trim()).IsEmpty();
    }

    [Test]
    public async Task Checkbox_ShowsAndChangesTheConsent()
    {
        var (host, cut) = await OpenAsync();
        using var _ = host;
        await Assert.That(cut.Find("#insights-consent").HasAttribute("checked")).IsFalse();

        await cut.Find("#insights-consent").ChangeAsync(new() { Value = true });

        await Assert.That(host.Insights.ConsentChanges).IsEquivalentTo(new[] { true });
        await Assert.That(cut.Find("#insights-consent").HasAttribute("checked")).IsTrue();
        await Assert.That(cut.Find("[role=status]").TextContent).Contains("eingeschaltet");
    }

    [Test]
    public async Task FailedChange_KeepsTheOldState_AndShowsAMessage()
    {
        var (host, cut) = await OpenAsync(api => api.ConsentFailWith = new InvalidOperationException("kaputt"));
        using var _ = host;

        await cut.Find("#insights-consent").ChangeAsync(new() { Value = true });

        await Assert.That(cut.Find("#insights-consent").HasAttribute("checked")).IsFalse();
        await Assert.That(cut.Find("[role=alert]").TextContent).DoesNotContain("kaputt");
    }

    [Test]
    public async Task DeletingTheProfile_UpdatesTheSwitch()
    {
        using var host = new UiHost();
        host.Insights.Enabled = true;
        host.Insights.Granted = true;
        await host.SignInAsync();
        var cut = host.Context.Render<Profile>();
        cut.WaitForState(() => cut.FindAll("#insights-consent[checked]").Count == 1);

        host.Insights.Granted = false; // der Server widerruft beim Löschen des Profils
        await cut.Find("#profile-delete").ClickAsync(new());
        await cut.Find("#profile-delete-confirm").ClickAsync(new());

        cut.WaitForState(() => cut.FindAll("#insights-consent[checked]").Count == 0);
        await Assert.That(cut.FindAll("#insights-consent").Count).IsEqualTo(1);
    }
}

[Category("Unit")]
public class InsightsNavigationTests
{
    [Test]
    [Arguments(false, 0)]
    [Arguments(true, 1)]
    public async Task Link_AppearsOnlyWhenTheFeatureIsOn(bool enabled, int links)
    {
        using var host = new UiHost();
        host.Insights.Enabled = enabled;
        await host.SignInAsync();

        var cut = host.Context.Render<NavMenu>();

        cut.WaitForState(() => cut.FindAll("a[href=insights]").Count == links);
        await Assert.That(cut.FindAll("a[href=insights]").Count).IsEqualTo(links);
    }
}
