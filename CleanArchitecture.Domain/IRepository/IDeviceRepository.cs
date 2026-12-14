using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Domain.IRepository;

public interface IDeviceRepository
{
    Task<IReadOnlyList<DeviceRegistration>> GetForUserAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Legt die Registrierung an oder aktualisiert sie nach den Regeln aus ADR 0009 (Umordnung, Höchstzahl).</summary>
    Task RegisterAsync(DeviceRegistration registration, CancellationToken cancellationToken = default);

    /// <summary>Löscht eine eigene Registrierung; <c>false</c>, wenn sie nicht existiert oder jemand anderem gehört.</summary>
    Task<bool> RemoveAsync(Guid id, string userId, CancellationToken cancellationToken = default);

    /// <summary>Alle Registrierungen samt offener Aufträge eines Nutzers; für das spätere Löschen des Kontos.</summary>
    Task DeleteAllForUserAsync(string userId, CancellationToken cancellationToken = default);

    Task DeleteNotRefreshedSinceAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default);
}
