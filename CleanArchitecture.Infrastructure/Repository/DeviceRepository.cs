using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.IRepository;
using CleanArchitecture.Infrastructure.Persistence.PostgreSql;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Repository;

public class DeviceRepository(AddPostgresSqlDbContext context) : IDeviceRepository
{
    public async Task<IReadOnlyList<DeviceRegistration>> GetForUserAsync(string userId, CancellationToken cancellationToken = default)
        => await context.DeviceRegistrations.AsNoTracking().Where(d => d.UserId == userId).ToListAsync(cancellationToken);

    public async Task RegisterAsync(DeviceRegistration registration, CancellationToken cancellationToken = default)
    {
        var existing = await context.DeviceRegistrations.FirstOrDefaultAsync(d => d.Id == registration.Id, cancellationToken);
        var sameToken = await context.DeviceRegistrations
            .Where(d => d.Token == registration.Token && d.Id != registration.Id)
            .ToListAsync(cancellationToken);
        // Das Token gehört höchstens einer Registrierung; offene Aufträge der alten fallen per Cascade weg.
        context.DeviceRegistrations.RemoveRange(sameToken);

        if (existing is not null && existing.UserId != registration.UserId)
        {
            // Nutzerwechsel: offene Aufträge des bisherigen Nutzers dürfen nicht beim neuen ankommen.
            context.PushDeliveries.RemoveRange(await context.PushDeliveries
                .Where(p => p.DeviceRegistrationId == existing.Id).ToListAsync(cancellationToken));
        }

        if (existing is null || existing.UserId != registration.UserId)
        {
            var removedIds = sameToken.Select(d => d.Id).Append(registration.Id).ToList();
            var others = await context.DeviceRegistrations
                .Where(d => d.UserId == registration.UserId && !removedIds.Contains(d.Id))
                .OrderByDescending(d => d.UpdatedAt)
                .ToListAsync(cancellationToken);
            context.DeviceRegistrations.RemoveRange(others.Skip(DeviceRegistration.MaxPerUser - 1));
        }

        if (existing is null)
        {
            context.DeviceRegistrations.Add(registration);
        }
        else
        {
            existing.UserId = registration.UserId;
            existing.Platform = registration.Platform;
            existing.Token = registration.Token;
            existing.P256dh = registration.P256dh;
            existing.Auth = registration.Auth;
            existing.Culture = registration.Culture;
            existing.UpdatedAt = registration.UpdatedAt;
        }

        // Ein SaveChanges: Entfernen und Anlegen in einer Transaktion.
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> RemoveAsync(Guid id, string userId, CancellationToken cancellationToken = default)
        => await context.DeviceRegistrations.Where(d => d.Id == id && d.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken) > 0;

    // Die Zustellaufträge fallen über den Fremdschlüssel (Cascade) mit weg.
    public async Task DeleteAllForUserAsync(string userId, CancellationToken cancellationToken = default)
        => await context.DeviceRegistrations.Where(d => d.UserId == userId).ExecuteDeleteAsync(cancellationToken);

    public async Task DeleteNotRefreshedSinceAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default)
        => await context.DeviceRegistrations.Where(d => d.UpdatedAt < cutoffUtc).ExecuteDeleteAsync(cancellationToken);
}
