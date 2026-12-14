using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Application.Push;

internal static class PushTransmission
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Sendet an ein Gerät. Fehler des Senders werden zu <see cref="PushSendStatus.Failed"/> mit dem Typnamen als Kennung;
    /// die Meldung der Ausnahme wird verworfen, weil sie das Token enthalten kann.
    /// </summary>
    public static async Task<PushSendResult> SendAsync(IPushSender sender, DeviceRegistration device, CancellationToken ct)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(Timeout);
        try
        {
            return await sender.SendAsync(
                new PushTarget(device.Platform, device.Token, device.P256dh, device.Auth), PushTexts.For(device.Culture), limit.Token);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            return PushSendResult.Failed(ex.GetType().Name);
        }
    }
}
