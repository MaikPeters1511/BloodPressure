using CleanArchitecture.Contracts;
using Microsoft.JSInterop;

namespace CleanArchitecture.Presentation.UI.Services;

/// <summary><c>Permission</c> ist <c>default</c>, <c>granted</c> oder <c>denied</c>.</summary>
public sealed record PushBrowserState(bool Supported, string Permission);

/// <summary>Push-API, Benachrichtigungsrecht und lokaler Speicher des Browsers (<c>wwwroot/js/push.js</c>).</summary>
public interface IPushInterop
{
    Task<PushBrowserState> GetStateAsync();

    /// <summary>Öffnet die Abfrage des Browsers; nur nach einem Klick aufrufen.</summary>
    Task<string> RequestPermissionAsync();

    Task<WebPushSubscription> SubscribeAsync(string publicKey);

    Task UnsubscribeAsync();

    Task<string?> GetItemAsync(string key);

    /// <summary><c>null</c> entfernt den Eintrag.</summary>
    Task SetItemAsync(string key, string? value);
}

public sealed class PushInterop(IJSRuntime js) : IPushInterop
{
    public async Task<PushBrowserState> GetStateAsync() => await js.InvokeAsync<PushBrowserState>("bpPush.state");

    public async Task<string> RequestPermissionAsync() => await js.InvokeAsync<string>("bpPush.requestPermission");

    public async Task<WebPushSubscription> SubscribeAsync(string publicKey)
        => await js.InvokeAsync<WebPushSubscription>("bpPush.subscribe", publicKey);

    public async Task UnsubscribeAsync() => await js.InvokeVoidAsync("bpPush.unsubscribe");

    public async Task<string?> GetItemAsync(string key) => await js.InvokeAsync<string?>("bpPush.getItem", key);

    public async Task SetItemAsync(string key, string? value) => await js.InvokeVoidAsync("bpPush.setItem", key, value);
}
