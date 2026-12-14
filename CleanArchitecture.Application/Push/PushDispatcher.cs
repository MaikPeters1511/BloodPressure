using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.IRepository;
using Microsoft.Extensions.Logging;

namespace CleanArchitecture.Application.Push;

/// <summary>Arbeitet die Outbox der kritischen Hinweise ab (ADR 0009).</summary>
public sealed class PushDispatcher(
    IPushDeliveryRepository deliveries,
    IDeviceRepository devices,
    IPushSender sender,
    PushOptions options,
    TimeProvider timeProvider,
    ILogger<PushDispatcher> logger)
{
    private const int MaxPerRun = 500;

    // Während dieser Zeit sendet keine andere Instanz denselben Auftrag; länger als das Zeitlimit je Versand.
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(2);

    private static readonly TimeSpan[] Delays =
    [
        TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromHours(1),
        TimeSpan.FromHours(2), TimeSpan.FromHours(6), TimeSpan.FromHours(12)
    ];

    public async Task DispatchDueAsync(CancellationToken ct)
    {
        if (!options.Enabled)
        {
            return;
        }

        for (var i = 0; i < MaxPerRun; i++)
        {
            var delivery = await deliveries.ClaimNextDueAsync(timeProvider.GetUtcNow().UtcDateTime, Lease, ct);
            if (delivery?.Device is not { } device)
            {
                return;
            }

            var result = await PushTransmission.SendAsync(sender, device, ct);
            if (result.Status == PushSendStatus.InvalidRegistration)
            {
                // Entfernt per Cascade auch die offenen Aufträge dieses Geräts.
                await devices.RemoveAsync(device.Id, device.UserId, ct);
                continue;
            }

            Record(delivery, result);
            await deliveries.SaveAsync(delivery, ct);
        }
    }

    public Task RemoveExpiredRegistrationsAsync(CancellationToken ct)
        => devices.DeleteNotRefreshedSinceAsync(timeProvider.GetUtcNow().UtcDateTime - options.RegistrationLifetime, ct);

    private void Record(PushDelivery delivery, PushSendResult result)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        delivery.Attempts++;
        delivery.LastError = result.ErrorCode is { Length: > 100 } code ? code[..100] : result.ErrorCode;

        if (result.Status == PushSendStatus.Accepted)
        {
            delivery.Status = PushDeliveryStatus.Sent;
            delivery.SentAt = now;
        }
        else if (delivery.Attempts >= options.MaxAttempts || now - delivery.CreatedAt >= options.MaxAge)
        {
            delivery.Status = PushDeliveryStatus.Failed;
            logger.LogWarning("Push für einen kritischen Hinweis endgültig fehlgeschlagen: Auftrag {DeliveryId}, {Attempts} Versuche, {Error}",
                delivery.Id, delivery.Attempts, delivery.LastError);
        }
        else
        {
            delivery.NextAttemptAt = now + Delays[Math.Min(delivery.Attempts, Delays.Length) - 1];
        }
    }
}
