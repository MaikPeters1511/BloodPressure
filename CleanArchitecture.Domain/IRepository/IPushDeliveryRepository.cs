using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Domain.IRepository;

public interface IPushDeliveryRepository
{
    /// <summary>
    /// Reserviert den nächsten fälligen Auftrag samt Gerät: Der nächste Versuch rückt um <paramref name="lease"/> nach hinten,
    /// sodass ihn keine andere Instanz gleichzeitig sendet.
    /// </summary>
    Task<PushDelivery?> ClaimNextDueAsync(DateTime nowUtc, TimeSpan lease, CancellationToken cancellationToken = default);

    Task SaveAsync(PushDelivery delivery, CancellationToken cancellationToken = default);
}
