using CleanArchitecture.Domain.IRepository;
using Microsoft.Extensions.Logging;

namespace CleanArchitecture.Application.Push;

/// <summary>Stellt Erinnerungen nach bestem Bemühen zu: begrenzte Versuche, kein gespeicherter Auftrag (ADR 0009).</summary>
public sealed class ReminderPushNotifier(
    IDeviceRepository devices,
    IPushSender sender,
    PushOptions options,
    TimeProvider timeProvider,
    ILogger<ReminderPushNotifier> logger)
{
    private const int Attempts = 3;

    public async Task NotifyAsync(string userId, CancellationToken ct)
    {
        if (!options.Enabled)
        {
            return;
        }

        foreach (var device in await devices.GetForUserAsync(userId, ct))
        {
            var result = PushSendResult.Failed("NotSent");
            for (var attempt = 1; attempt <= Attempts && result.Status == PushSendStatus.Failed; attempt++)
            {
                if (attempt > 1)
                {
                    await Task.Delay(options.ReminderRetryDelay, timeProvider, ct);
                }

                result = await PushTransmission.SendAsync(sender, device, ct);
            }

            if (result.Status == PushSendStatus.InvalidRegistration)
            {
                await devices.RemoveAsync(device.Id, userId, ct);
            }
            else if (result.Status == PushSendStatus.Failed)
            {
                logger.LogWarning("Push für eine Erinnerung fehlgeschlagen: Gerät {DeviceId}, {Error}", device.Id, result.ErrorCode);
            }
        }
    }
}
