using System.Net;
using CleanArchitecture.Contracts;
using CleanArchitecture.Presentation.Maui.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Refit;

namespace CleanArchitecture.Presentation.Maui.Core.ViewModels;

/// <summary>Einwilligung in persönliche Tipps (Abschnitt im Profil).</summary>
public sealed partial class InsightsConsentViewModel : ObservableObject
{
    private readonly IInsightApi _api;
    private readonly SessionService _session;
    private readonly INavigator _navigator;
    private readonly IDialogService _dialogs;
    private readonly ILocalizer _l;
    private readonly ILogger _logger;
    private bool _isGranted;
    private bool _changing;

    public InsightsConsentViewModel(
        IInsightApi api, SessionService session, INavigator navigator, IDialogService dialogs, ILocalizer localizer,
        ILogger<InsightsConsentViewModel>? logger = null)
    {
        _api = api;
        _session = session;
        _navigator = navigator;
        _dialogs = dialogs;
        _l = localizer;
        _logger = logger ?? NullLogger<InsightsConsentViewModel>.Instance;
    }

    [ObservableProperty]
    private bool _isAvailable;

    [ObservableProperty]
    private string? _errorMessage;

    /// <summary>Stand des Schalters. Nur eine Änderung durch den Nutzer wird gespeichert.</summary>
    public bool IsGranted
    {
        get => _isGranted;
        set
        {
            if (value == _isGranted)
            {
                return;
            }

            if (_changing)
            {
                OnPropertyChanged(); // Schalter zurückstellen, solange noch gespeichert wird.
                return;
            }

            _ = ChangeAsync(value);
        }
    }

    [RelayCommand]
    private async Task InitializeAsync()
    {
        if (!_session.IsAuthenticated)
        {
            return;
        }

        ErrorMessage = null;
        try
        {
            Show((await _api.GetConsentAsync()).Granted);
            IsAvailable = true;
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            IsAvailable = false;
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            await SignOutAsync();
        }
        catch (Exception ex)
        {
            // Ohne bekannten Stand keinen Schalter anbieten; die übrige Profilseite bleibt nutzbar.
            _logger.LogError(ex, "Einwilligung konnte nicht geladen werden");
            IsAvailable = false;
        }
    }

    [RelayCommand]
    private async Task OpenAsync() => await _navigator.GoToInsightsAsync();

    private async Task ChangeAsync(bool granted)
    {
        var previous = _isGranted;
        _changing = true;
        ErrorMessage = null;
        Show(granted);
        try
        {
            Show((await _api.SetConsentAsync(new InsightConsentRequest(granted))).Granted);
            _dialogs.Announce(_l[_isGranted ? "Insights_ConsentOn" : "Insights_ConsentOff"]);
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            Show(previous);
            await SignOutAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Einwilligung konnte nicht geändert werden");
            Show(previous);
            ErrorMessage = _l["Error_Generic"];
            _dialogs.Announce(ErrorMessage);
        }
        finally
        {
            _changing = false;
        }
    }

    private void Show(bool granted) => SetProperty(ref _isGranted, granted, nameof(IsGranted));

    private async Task SignOutAsync()
    {
        await _session.LogoutAsync();
        await _navigator.GoToLoginAsync();
    }
}
