using System.Net;
using System.Security.Cryptography;
using System.Text;
using CleanArchitecture.Contracts;
using Microsoft.Extensions.Logging;
using Refit;

namespace CleanArchitecture.Presentation.UI.Services;

public enum PushStatus
{
    /// <summary>Der Server bietet Push nicht an (oder ist nicht erreichbar): nichts anzeigen.</summary>
    Unavailable,
    Unsupported,
    Off,
    Active,
    Denied
}

/// <summary>
/// Web-Push dieses Browsers (Push-Spec). Die Wahl „aktiv“ liegt im Browser und ist an den Nutzer gebunden, der sie
/// getroffen hat (nur als Hash), damit sich niemand ungefragt Hinweise eines anderen oder für sich selbst einhandelt.
/// </summary>
public sealed class PushService(
    IDeviceApi api,
    IPushInterop browser,
    ITokenStorage sessionStorage,
    AuthSession auth,
    ILanguageService language,
    ILogger<PushService> logger)
{
    private const string InstallationKey = "bp.push.installation";
    private const string OwnerKey = "bp.push.owner";
    private const string PendingDeleteKey = "bp.push.pendingDelete";

    // Im sessionStorage: nach einem Neuladen ist die Adresse der Anmeldung nicht mehr bekannt.
    private const string SessionUserKey = "bp.push.user";

    private bool _synced;

    public async Task<PushStatus> LoadAsync()
    {
        if (await KeyAsync() is not { } key)
        {
            return PushStatus.Unavailable;
        }

        var state = await browser.GetStateAsync();
        if (!state.Supported)
        {
            return PushStatus.Unsupported;
        }

        var user = await CurrentUserAsync();
        var owner = await browser.GetItemAsync(OwnerKey);
        if (owner is not null && user is not null && owner != user)
        {
            // Anderer Nutzer in diesem Browser: die alte Subscription endet, er wird nicht ungefragt angemeldet.
            await ForgetSubscriptionAsync();
            owner = null;
        }

        if (state.Permission == "denied")
        {
            if (owner is not null)
            {
                await DisableAsync();
            }

            return PushStatus.Denied;
        }

        if (owner is null || owner != user)
        {
            return PushStatus.Off;
        }

        if (state.Permission != "granted")
        {
            await DisableAsync();
            return PushStatus.Off;
        }

        try
        {
            await RegisterAsync(key);
        }
        catch (Exception ex)
        {
            // Die Wahl bleibt bestehen; der nächste Start versucht es erneut.
            logger.LogWarning("Push-Registrierung konnte nicht erneuert werden ({Error})", ex.GetType().Name);
        }

        return PushStatus.Active;
    }

    /// <summary>Fragt die Berechtigung an und registriert. Wirft, wenn die Registrierung scheitert; Push bleibt dann aus.</summary>
    public async Task<PushStatus> EnableAsync()
    {
        // Zuerst: Browser verlangen die Abfrage unmittelbar nach dem Klick.
        var permission = await browser.RequestPermissionAsync();
        if (permission != "granted")
        {
            return permission == "denied" ? PushStatus.Denied : PushStatus.Off;
        }

        if (await KeyAsync() is not { } key)
        {
            return PushStatus.Unavailable;
        }

        try
        {
            await RegisterAsync(key);
        }
        catch
        {
            await ForgetSubscriptionAsync();
            throw;
        }

        await browser.SetItemAsync(OwnerKey, await CurrentUserAsync());
        await browser.SetItemAsync(PendingDeleteKey, null);
        return PushStatus.Active;
    }

    /// <summary>Schaltet Push für diesen Browser aus. Ohne Netz wird die Löschung am Server vorgemerkt.</summary>
    public async Task DisableAsync()
    {
        await ForgetSubscriptionAsync();
        await browser.SetItemAsync(PendingDeleteKey, "true");
        await DeletePendingAsync();
    }

    /// <summary>Vor dem Abmelden aufrufen, solange die Tokens noch gelten.</summary>
    public async Task SignOutAsync()
    {
        try
        {
            if (await browser.GetItemAsync(OwnerKey) is not null)
            {
                await DisableAsync();
            }

            await sessionStorage.RemoveAsync(SessionUserKey);
        }
        catch (Exception ex)
        {
            // Abmelden darf nicht an Push scheitern.
            logger.LogWarning("Push konnte beim Abmelden nicht ausgeschaltet werden ({Error})", ex.GetType().Name);
        }

        Reset();
    }

    /// <summary>Nach Anmeldung bzw. Start: Vorgemerktes nachholen und die Registrierung erneuern (sonst 60 Tage Ablauf).</summary>
    public async Task SyncAsync()
    {
        if (_synced || !auth.IsAuthenticated)
        {
            return;
        }

        // Vor dem ersten await gesetzt: eine Token-Erneuerung während des Abgleichs löst sonst einen zweiten aus.
        _synced = true;
        try
        {
            await CurrentUserAsync();
            await DeletePendingAsync();
            if (await browser.GetItemAsync(OwnerKey) is not null)
            {
                await LoadAsync();
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning("Push konnte nicht abgeglichen werden ({Error})", ex.GetType().Name);
        }
    }

    public void Reset() => _synced = false;

    private async Task<string?> KeyAsync()
    {
        try
        {
            return (await api.GetWebPushKeyAsync()).PublicKey;
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
        catch (Exception ex)
        {
            logger.LogWarning("Verfügbarkeit von Push konnte nicht ermittelt werden ({Error})", ex.GetType().Name);
            return null;
        }
    }

    // Endpunkt und Schlüssel sind geheim: nie loggen (Fehler oben nur mit Typnamen).
    private async Task RegisterAsync(string publicKey)
    {
        var subscription = await browser.SubscribeAsync(publicKey);
        await api.RegisterAsync(
            await InstallationIdAsync(), new DeviceRegistrationRequest("web", language.Current, Subscription: subscription));
    }

    private async Task ForgetSubscriptionAsync()
    {
        await browser.UnsubscribeAsync();
        await browser.SetItemAsync(OwnerKey, null);
    }

    private async Task DeletePendingAsync()
    {
        if (await browser.GetItemAsync(PendingDeleteKey) is null)
        {
            return;
        }

        try
        {
            await api.RemoveAsync(await InstallationIdAsync());
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            // Schon gelöscht (oder inzwischen einem anderen Nutzer zugeordnet).
        }
        catch (Exception ex)
        {
            logger.LogWarning("Push-Registrierung wird später gelöscht ({Error})", ex.GetType().Name);
            return;
        }

        await browser.SetItemAsync(PendingDeleteKey, null);
    }

    private async Task<Guid> InstallationIdAsync()
    {
        if (Guid.TryParse(await browser.GetItemAsync(InstallationKey), out var id))
        {
            return id;
        }

        id = Guid.NewGuid();
        await browser.SetItemAsync(InstallationKey, id.ToString());
        return id;
    }

    private async Task<string?> CurrentUserAsync()
    {
        if (auth.Email is not { Length: > 0 } email)
        {
            return await sessionStorage.GetAsync(SessionUserKey);
        }

        var user = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(email.Trim().ToUpperInvariant())));
        await sessionStorage.SetAsync(SessionUserKey, user);
        return user;
    }
}
