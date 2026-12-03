using System.Net;
using CleanArchitecture.Presentation.Maui.Core.Services;
using CleanArchitecture.Presentation.Maui.Core.ViewModels;

namespace CleanArchitecture.Maui.Tests;

[Category("Unit")]
public class InsightsViewModelTests
{
    private readonly FakeInsightApi _api = new();
    private readonly FakeNavigator _nav = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly Microsoft.Extensions.Time.Testing.FakeTimeProvider _time = Clock.Fixed();

    private async Task<InsightsViewModel> CreateAsync(bool signedIn = true, System.Globalization.CultureInfo? culture = null)
    {
        var session = new SessionService(new FakeSecureStore(), new FakeAuthApi(), _time);
        if (signedIn)
        {
            await session.LoginAsync("a@example.test", "pw");
        }

        var vm = new InsightsViewModel(_api, session, _nav, _dialogs, new ResxLocalizer(culture ?? Culture.De), _time);
        await vm.InitializeCommand.ExecuteAsync(null);
        return vm;
    }

    [Test]
    public async Task NotSignedIn_NavigatesToLogin()
    {
        await CreateAsync(signedIn: false);

        await Assert.That(_nav.Visited).IsEquivalentTo(new[] { "login" });
    }

    [Test]
    public async Task FeatureOff_OffersNothing()
    {
        _api.Enabled = false;

        var vm = await CreateAsync();

        await Assert.That(vm.IsOff).IsTrue();
        await Assert.That(vm.CanGenerate).IsFalse();
    }

    [Test]
    public async Task WithoutConsent_PointsToTheProfile()
    {
        _api.Granted = false;
        var vm = await CreateAsync();

        await Assert.That(vm.NeedsConsent).IsTrue();
        await Assert.That(vm.CanGenerate).IsFalse();
        await vm.OpenProfileCommand.ExecuteAsync(null);
        await Assert.That(_nav.Visited).IsEquivalentTo(new[] { "profile" });
    }

    [Test]
    [Arguments("de")]
    [Arguments("en")]
    public async Task Generate_SendsLanguageAndTimeZone(string language)
    {
        var vm = await CreateAsync(culture: language == "en" ? Culture.En : Culture.De);

        await vm.GenerateCommand.ExecuteAsync(null);

        var request = _api.Requests.Single();
        await Assert.That(request.Language).IsEqualTo(language);
        await Assert.That(request.TimeZoneId).IsEqualTo("UTC");
    }

    [Test]
    public async Task Result_IsShown_WithHintTipsSourceAndDisclaimer_AndAnnounced()
    {
        var vm = await CreateAsync();

        await vm.GenerateCommand.ExecuteAsync(null);

        await Assert.That(vm.HasResult).IsTrue();
        await Assert.That(vm.DoctorHint).IsEqualTo("Sprich mit deiner Ärztin.");
        await Assert.That(vm.HasDoctorHint).IsTrue();
        await Assert.That(vm.Observations).IsEquivalentTo(new[] { "Beobachtung eins" });
        await Assert.That(vm.Tips.Select(t => t.Title)).IsEquivalentTo(new[] { "Weniger Salz", "Ruhig messen" });
        await Assert.That(vm.Tips[0].CategoryText).IsEqualTo("Alltag");
        await Assert.That(vm.Tips[0].Summary).Contains("Salztext");
        await Assert.That(vm.SourceText).Contains("ohne KI");
        await Assert.That(vm.Disclaimer).IsEqualTo("Keine Diagnose.");
        // Der Arzthinweis steht auch in der Ansage, nicht nur sichtbar.
        await Assert.That(_dialogs.Announcements.Last()).Contains("Sprich mit deiner Ärztin.");
    }

    [Test]
    public async Task ConsentWithdrawnElsewhere_ShowsTheConsentNotice()
    {
        var vm = await CreateAsync();
        _api.GenerateFailWith = ApiExceptions.Create(HttpStatusCode.Forbidden);

        await vm.GenerateCommand.ExecuteAsync(null);

        await Assert.That(vm.NeedsConsent).IsTrue();
        await Assert.That(vm.HasResult).IsFalse();
    }

    [Test]
    public async Task BusyServer_AsksToTryAgainLater()
    {
        var vm = await CreateAsync();
        _api.GenerateFailWith = ApiExceptions.Create(HttpStatusCode.TooManyRequests);

        await vm.GenerateCommand.ExecuteAsync(null);

        await Assert.That(vm.Message).Contains("gleich noch einmal");
    }

    [Test]
    public async Task Failure_ShowsAPlainMessage()
    {
        var vm = await CreateAsync();
        _api.GenerateFailWith = new InvalidOperationException("geheime Details");

        await vm.GenerateCommand.ExecuteAsync(null);

        await Assert.That(vm.Message).IsNotNull().And.DoesNotContain("geheime");
        await Assert.That(vm.HasResult).IsFalse();
    }

    [Test]
    public async Task Cancel_StopsTheRequest_WithoutAnError()
    {
        var vm = await CreateAsync();
        _api.Gate = new TaskCompletionSource();

        var running = vm.GenerateCommand.ExecuteAsync(null);
        await Assert.That(vm.IsBusy).IsTrue();
        vm.CancelCommand.Execute(null);
        await running;

        await Assert.That(vm.IsBusy).IsFalse();
        await Assert.That(vm.StatusMessage).IsEqualTo("Abgebrochen.");
        await Assert.That(vm.Message).IsNull();
        await Assert.That(vm.HasResult).IsFalse();
    }
}

[Category("Unit")]
public class InsightsConsentViewModelTests
{
    private readonly FakeInsightApi _api = new() { Granted = false };
    private readonly FakeNavigator _nav = new();
    private readonly FakeDialogs _dialogs = new();

    private async Task<InsightsConsentViewModel> CreateAsync()
    {
        var session = new SessionService(new FakeSecureStore(), new FakeAuthApi(), Clock.Fixed());
        await session.LoginAsync("a@example.test", "pw");
        var vm = new InsightsConsentViewModel(_api, session, _nav, _dialogs, new ResxLocalizer(Culture.De));
        await vm.InitializeCommand.ExecuteAsync(null);
        return vm;
    }

    [Test]
    public async Task FeatureOff_HidesTheSection()
    {
        _api.Enabled = false;

        await Assert.That((await CreateAsync()).IsAvailable).IsFalse();
    }

    [Test]
    public async Task Loading_DoesNotWriteTheConsentBack()
    {
        _api.Granted = true;

        var vm = await CreateAsync();

        await Assert.That(vm.IsAvailable).IsTrue();
        await Assert.That(vm.IsGranted).IsTrue();
        await Assert.That(_api.ConsentChanges).IsEmpty();
    }

    [Test]
    public async Task Switching_StoresTheConsent_AndAnnouncesIt()
    {
        var vm = await CreateAsync();

        vm.IsGranted = true;

        await Assert.That(_api.ConsentChanges).IsEquivalentTo(new[] { true });
        await Assert.That(vm.IsGranted).IsTrue();
        await Assert.That(_dialogs.Announcements.Last()).Contains("eingeschaltet");
    }

    [Test]
    public async Task FailedChange_RevertsTheSwitch()
    {
        var vm = await CreateAsync();
        _api.ConsentFailWith = new InvalidOperationException("kaputt");
        var notified = new List<string?>();
        vm.PropertyChanged += (_, e) => notified.Add(e.PropertyName);

        vm.IsGranted = true;

        await Assert.That(vm.IsGranted).IsFalse();
        await Assert.That(notified.Count(n => n == nameof(vm.IsGranted))).IsEqualTo(2);
        await Assert.That(vm.ErrorMessage).IsNotNull().And.DoesNotContain("kaputt");
    }

    [Test]
    public async Task Open_NavigatesToTheTips()
    {
        _api.Granted = true;
        var vm = await CreateAsync();

        await vm.OpenCommand.ExecuteAsync(null);

        await Assert.That(_nav.Visited).IsEquivalentTo(new[] { "insights" });
    }
}
