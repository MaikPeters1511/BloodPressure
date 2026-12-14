using CleanArchitecture.Application.Push;

namespace CleanArchitecture.Presentation.API.Infrastructure;

/// <summary>Sendet fällige Zustellaufträge und entfernt abgelaufene Registrierungen (ADR 0009).</summary>
public sealed class PushWorker(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<PushWorker> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);
        try
        {
            do
            {
                await RunOnceAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // Normales Herunterfahren.
        }
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var dispatcher = scope.ServiceProvider.GetRequiredService<PushDispatcher>();
            await dispatcher.DispatchDueAsync(ct);
            await dispatcher.RemoveExpiredRegistrationsAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Verarbeitung der Push-Zustellung fehlgeschlagen");
        }
    }
}
