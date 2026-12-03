using System.Net;
using CleanArchitecture.Contracts;
using Microsoft.Extensions.Logging;
using Refit;

namespace CleanArchitecture.Presentation.UI.Services;

/// <summary>Merkt sich für die Navigation, ob der Server die persönlichen Tipps anbietet (sonst 404).</summary>
public sealed class InsightsFeature(IInsightApi api, ILogger<InsightsFeature> logger)
{
    public bool Available { get; private set; }

    public event Action? Changed;

    public async Task RefreshAsync()
    {
        try
        {
            await api.GetConsentAsync();
            Set(true);
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            Set(false);
        }
        catch (Exception ex)
        {
            // Nur der Navigationspunkt hängt daran; ein Ausfall darf die Navigation nicht stören.
            logger.LogWarning(ex, "Verfügbarkeit der Tipps konnte nicht ermittelt werden");
            Set(false);
        }
    }

    public void Reset() => Set(false);

    private void Set(bool available)
    {
        Available = available;
        Changed?.Invoke();
    }
}
