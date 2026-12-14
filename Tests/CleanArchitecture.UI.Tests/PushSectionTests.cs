using System.Net;
using Bunit;
using CleanArchitecture.Presentation.UI.Components;
using CleanArchitecture.Presentation.UI.Layout;
using CleanArchitecture.Presentation.UI.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CleanArchitecture.UI.Tests;

/// <summary>Web-Push in der Blazor-Oberfläche (Push-Spec, Requirement „Web-Push in der Blazor-Oberfläche“).</summary>
[Category("Unit")]
public class PushSectionTests
{
    private const string Installation = "bp.push.installation";
    private const string Owner = "bp.push.owner";
    private const string Pending = "bp.push.pendingDelete";

    private static async Task<UiHost> HostAsync(string culture = "de")
    {
        var host = new UiHost(culture);
        host.Devices.Enabled = true;
        await host.SignInAsync();
        return host;
    }

    private static IRenderedComponent<PushSection> Render(UiHost host) => host.Context.Render<PushSection>();

    private static PushService Service(UiHost host) => host.Context.Services.GetRequiredService<PushService>();

    private static void Activate(IRenderedComponent<PushSection> cut)
    {
        cut.Find("#push-toggle").Click();
        cut.Find("#push-confirm").Click();
    }

    [Test]
    public async Task ServerHasPushSwitchedOff_ShowsNothing_AndAsksForNothing()
    {
        using var host = new UiHost();
        await host.SignInAsync();

        var cut = Render(host);

        await Assert.That(cut.Markup.Trim()).IsEmpty();
        await Assert.That(host.Push.PermissionRequests).IsEqualTo(0);
    }

    [Test]
    public async Task UnsupportedBrowser_ShowsAHintInsteadOfTheSwitch()
    {
        using var host = await HostAsync();
        host.Push.Supported = false;

        var cut = Render(host);

        await Assert.That(cut.Find("#push-section").TextContent).Contains("nicht unterstützt");
        await Assert.That(cut.FindAll("#push-toggle")).IsEmpty();
    }

    [Test]
    public async Task Loading_NeverAsksForPermission()
    {
        using var host = await HostAsync();

        var cut = Render(host);

        await Assert.That(cut.Find("fieldset#push-section legend").TextContent).IsEqualTo("Benachrichtigungen");
        await Assert.That(cut.Find("#push-toggle").TextContent).Contains("Push-Hinweise aktivieren");
        await Assert.That(host.Push.PermissionRequests).IsEqualTo(0);
        await Assert.That(host.Devices.Registered).IsEmpty();
    }

    [Test]
    public async Task NotNow_ClosesTheExplanation_WithoutAskingTheBrowser()
    {
        using var host = await HostAsync();
        var cut = Render(host);
        cut.Find("#push-toggle").Click();
        await Assert.That(cut.Find("#push-explain").TextContent).Contains("keine Messwerte");

        cut.Find("#push-later").Click();

        await Assert.That(cut.FindAll("#push-explain")).IsEmpty();
        await Assert.That(host.Push.PermissionRequests).IsEqualTo(0);
        await Assert.That(host.Push.Subscribed).IsFalse();
    }

    [Test]
    public async Task Activate_SubscribesWithTheServerKey_AndRegistersTheBrowser()
    {
        using var host = await HostAsync();
        var cut = Render(host);

        Activate(cut);

        await Assert.That(host.Push.PermissionRequests).IsEqualTo(1);
        await Assert.That(host.Push.SubscribeKeys).IsEquivalentTo(new[] { "public-key" });
        var (id, request) = host.Devices.Registered.Single();
        await Assert.That(id.ToString()).IsEqualTo(host.Push.Items[Installation]);
        await Assert.That(request.Platform).IsEqualTo("web");
        await Assert.That(request.Culture).IsEqualTo("de");
        await Assert.That(request.Subscription!.Endpoint).IsEqualTo(FakePushInterop.Endpoint);
        await Assert.That(cut.Find("[role=status]").TextContent).Contains("Push-Hinweise sind aktiv");
        await Assert.That(cut.Find("#push-toggle").TextContent).Contains("ausschalten");
        // Gemerkt wird nur ein Hash, nie die Adresse selbst.
        await Assert.That(host.Push.Items[Owner]).DoesNotContain("example");
    }

    [Test]
    public async Task Activate_AndTheBrowserRefuses_ExplainsIt_AndRegistersNothing()
    {
        using var host = await HostAsync();
        host.Push.PermissionAnswer = "denied";
        var cut = Render(host);

        Activate(cut);

        await Assert.That(cut.Find("#push-section").TextContent).Contains("Browser-Einstellungen");
        await Assert.That(cut.FindAll("#push-toggle")).IsEmpty();
        await Assert.That(host.Devices.Registered).IsEmpty();
    }

    [Test]
    public async Task BlockedInTheBrowser_ShowsHowToChangeIt()
    {
        using var host = await HostAsync();
        host.Push.Permission = "denied";

        var cut = Render(host);

        await Assert.That(cut.Find("#push-section").TextContent).Contains("Browser-Einstellungen");
        await Assert.That(cut.FindAll("#push-toggle")).IsEmpty();
        await Assert.That(host.Devices.Registered).IsEmpty();
    }

    [Test]
    public async Task PermissionWithdrawnLater_RemovesTheRegistration()
    {
        using var host = await HostAsync();
        Activate(Render(host));
        host.Push.Permission = "denied";

        Render(host);

        await Assert.That(host.Push.Subscribed).IsFalse();
        await Assert.That(host.Devices.Removed).Count().IsEqualTo(1);
        await Assert.That(host.Push.Items.ContainsKey(Owner)).IsFalse();
    }

    [Test]
    public async Task SwitchOff_UnsubscribesAndRemoves()
    {
        using var host = await HostAsync();
        var cut = Render(host);
        Activate(cut);

        cut.Find("#push-toggle").Click();

        await Assert.That(host.Push.Subscribed).IsFalse();
        await Assert.That(host.Devices.Removed).Count().IsEqualTo(1);
        await Assert.That(cut.Find("[role=status]").TextContent).Contains("Push-Hinweise sind aus");
        await Assert.That(host.Push.Items.ContainsKey(Owner)).IsFalse();
    }

    [Test]
    public async Task SwitchOff_WithoutNetwork_IsMadeUpForLater()
    {
        using var host = await HostAsync();
        var cut = Render(host);
        Activate(cut);
        host.Devices.RemoveFailsWith = new HttpRequestException("offline");

        cut.Find("#push-toggle").Click();
        await Assert.That(host.Push.Subscribed).IsFalse();
        await Assert.That(host.Push.Items.ContainsKey(Pending)).IsTrue();

        host.Devices.RemoveFailsWith = ApiExceptions.Create(HttpStatusCode.NotFound);
        await Service(host).SyncAsync();

        await Assert.That(host.Push.Items.ContainsKey(Pending)).IsFalse();
    }

    [Test]
    public async Task RegistrationFails_ShowsAMessage_AndLeavesPushOff()
    {
        using var host = await HostAsync();
        host.Devices.RegisterFailsWith = ApiExceptions.Create(HttpStatusCode.InternalServerError);
        var cut = Render(host);

        Activate(cut);

        await Assert.That(cut.Find("[role=alert]").TextContent).Contains("schiefgegangen");
        await Assert.That(host.Push.Subscribed).IsFalse();
        await Assert.That(host.Push.Items.ContainsKey(Owner)).IsFalse();
    }

    [Test]
    public async Task NextStart_RenewsTheRegistrationOfTheSameUser()
    {
        using var host = await HostAsync();
        Activate(Render(host));
        Service(host).Reset();

        await Service(host).SyncAsync();
        await Service(host).SyncAsync();

        // Einmal beim Aktivieren, einmal beim Start; der zweite Aufruf derselben Sitzung sendet nichts.
        await Assert.That(host.Devices.Registered).Count().IsEqualTo(2);
        await Assert.That(host.Push.PermissionRequests).IsEqualTo(1);
    }

    [Test]
    public async Task AnotherUserInTheSameBrowser_IsNotSubscribedUnasked()
    {
        using var host = await HostAsync();
        Activate(Render(host));
        await host.Session.LoginAsync("b@example.test", "pw");
        Service(host).Reset();

        await Service(host).SyncAsync();

        await Assert.That(host.Devices.Registered).Count().IsEqualTo(1);
        await Assert.That(host.Push.Subscribed).IsFalse();
        await Assert.That(host.Push.Items.ContainsKey(Owner)).IsFalse();
    }

    [Test]
    public async Task SigningOut_RemovesTheDevice_BeforeTheTokensAreGone()
    {
        using var host = await HostAsync();
        Activate(Render(host));
        var menu = host.Context.Render<NavMenu>();
        host.Calls.Clear();

        menu.Find("#logout-button").Click();

        menu.WaitForState(() => host.CurrentPath == "/login");
        await Assert.That(host.Calls).IsEquivalentTo(new[] { "unsubscribe", "remove", "logout" }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(host.Push.Items.ContainsKey(Owner)).IsFalse();
    }

    [Test]
    public async Task English_UsesEnglishTexts()
    {
        using var host = await HostAsync("en");

        var cut = Render(host);
        cut.Find("#push-toggle").Click();

        await Assert.That(cut.Find("legend").TextContent).IsEqualTo("Notifications");
        await Assert.That(cut.Find("#push-confirm").TextContent).Contains("Enable");
        await Assert.That(cut.Find("#push-later").TextContent).Contains("Not now");
    }
}
