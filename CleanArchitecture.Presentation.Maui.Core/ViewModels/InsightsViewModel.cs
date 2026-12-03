using System.Collections.ObjectModel;
using System.Net;
using CleanArchitecture.Contracts;
using CleanArchitecture.Presentation.Maui.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Refit;

namespace CleanArchitecture.Presentation.Maui.Core.ViewModels;

/// <summary>Ein Tipp, fertig lokalisiert; <see cref="Summary"/> ist die vollständige Screenreader-Ansage.</summary>
public sealed record InsightTipItem(string Title, string Text, string CategoryText, string Summary);

/// <summary>Persönliche Tipps vom Server. Das Ergebnis lebt nur in diesem Zustand: nie loggen, nie ablegen.</summary>
public sealed partial class InsightsViewModel : ObservableObject
{
    private readonly IInsightApi _api;
    private readonly SessionService _session;
    private readonly INavigator _navigator;
    private readonly IDialogService _dialogs;
    private readonly ILocalizer _l;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private CancellationTokenSource? _cancellation;

    public InsightsViewModel(
        IInsightApi api, SessionService session, INavigator navigator, IDialogService dialogs, ILocalizer localizer, TimeProvider time,
        ILogger<InsightsViewModel>? logger = null)
    {
        _api = api;
        _session = session;
        _navigator = navigator;
        _dialogs = dialogs;
        _l = localizer;
        _time = time;
        _logger = logger ?? NullLogger<InsightsViewModel>.Instance;
    }

    public ObservableCollection<string> Observations { get; } = [];

    public ObservableCollection<InsightTipItem> Tips { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanGenerate))]
    private bool _isOff;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanGenerate))]
    private bool _needsConsent;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanGenerate))]
    private bool _isLoaded;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanGenerate))]
    private bool _isBusy;

    [ObservableProperty]
    private bool _hasResult;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDoctorHint))]
    private string? _doctorHint;

    [ObservableProperty]
    private string? _sourceText;

    [ObservableProperty]
    private string? _disclaimer;

    [ObservableProperty]
    private string? _message;

    [ObservableProperty]
    private string? _statusMessage;

    public bool HasDoctorHint => DoctorHint is not null;

    public bool CanGenerate => IsLoaded && !IsOff && !NeedsConsent && !IsBusy;

    [RelayCommand]
    private async Task InitializeAsync()
    {
        if (!_session.IsAuthenticated)
        {
            await _navigator.GoToLoginAsync();
            return;
        }

        Message = null;
        try
        {
            IsOff = false;
            NeedsConsent = !(await _api.GetConsentAsync()).Granted;
            IsLoaded = true;
            if (NeedsConsent)
            {
                Clear();
            }
        }
        catch (Exception ex)
        {
            await HandleAsync(ex, "Einwilligung konnte nicht geladen werden");
        }
    }

    [RelayCommand]
    private async Task GenerateAsync()
    {
        if (IsBusy)
        {
            return;
        }

        using var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        IsBusy = true;
        Clear();
        Message = null;
        Say(_l["Insights_Working"]);
        try
        {
            var result = await _api.GenerateAsync(new InsightRequest(Language: _l.Culture.TwoLetterISOLanguageName, TimeZoneId: TimeZoneId()), cancellation.Token);
            Show(result);
        }
        catch (Exception) when (cancellation.IsCancellationRequested)
        {
            Say(_l["Insights_Cancelled"]);
        }
        catch (Exception ex)
        {
            StatusMessage = null;
            await HandleAsync(ex, "Tipps konnten nicht erstellt werden");
        }
        finally
        {
            _cancellation = null;
            IsBusy = false;
        }
    }

    /// <summary>Bricht eine laufende Anfrage ab (auch beim Verlassen der Seite).</summary>
    [RelayCommand]
    private void Cancel() => _cancellation?.Cancel();

    [RelayCommand]
    private async Task OpenProfileAsync() => await _navigator.GoToProfileAsync();

    private void Show(InsightDto result)
    {
        foreach (var observation in result.Observations)
        {
            Observations.Add(observation);
        }

        foreach (var tip in result.Tips)
        {
            var category = _l[tip.Category == "measuring" ? "Insights_Measuring" : "Insights_Lifestyle"];
            Tips.Add(new InsightTipItem(tip.Title, tip.Text, category, $"{tip.Title}, {category}. {tip.Text}"));
        }

        DoctorHint = result.DoctorHint;
        SourceText = _l["Insights_SourceRules"];
        Disclaimer = result.Disclaimer;
        HasResult = true;
        StatusMessage = _l["Insights_Done"];
        // Der Arzthinweis gehört in die Ansage: Wer nur hört, darf ihn nicht überspringen müssen.
        _dialogs.Announce(result.DoctorHint is null ? StatusMessage : $"{StatusMessage} {_l["Insights_Doctor"]}: {result.DoctorHint}");
    }

    private void Clear()
    {
        Observations.Clear();
        Tips.Clear();
        DoctorHint = null;
        SourceText = null;
        Disclaimer = null;
        HasResult = false;
        StatusMessage = null;
    }

    private void Say(string status)
    {
        StatusMessage = status;
        _dialogs.Announce(status);
    }

    private async Task HandleAsync(Exception exception, string logMessage)
    {
        switch ((exception as ApiException)?.StatusCode)
        {
            case HttpStatusCode.Unauthorized:
                await _session.LogoutAsync();
                await _navigator.GoToLoginAsync();
                break;
            case HttpStatusCode.NotFound:
                IsOff = true;
                break;
            case HttpStatusCode.Forbidden:
                NeedsConsent = true;
                break;
            case HttpStatusCode.TooManyRequests:
                Message = _l["Insights_Busy"];
                _dialogs.Announce(Message);
                break;
            default:
                _logger.LogError(exception, "{Message}", logMessage);
                Message = _l["Error_Generic"];
                _dialogs.Announce(Message);
                break;
        }
    }

    // Der Server erwartet eine IANA-Kennung; liefert das Gerät keine, gilt sein Standard (Europe/Berlin).
    private string? TimeZoneId()
    {
        var id = _time.LocalTimeZone.Id;
        return id == "UTC" || id.Contains('/') ? id : null;
    }
}
