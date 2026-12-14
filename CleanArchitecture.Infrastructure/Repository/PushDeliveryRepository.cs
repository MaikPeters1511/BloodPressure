using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.IRepository;
using CleanArchitecture.Infrastructure.Persistence.PostgreSql;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Repository;

public class PushDeliveryRepository(AddPostgresSqlDbContext context) : IPushDeliveryRepository
{
    public async Task<PushDelivery?> ClaimNextDueAsync(DateTime nowUtc, TimeSpan lease, CancellationToken cancellationToken = default)
    {
        var until = nowUtc + lease;
        // Eine Anweisung: SKIP LOCKED überspringt Aufträge, die eine andere Instanz gerade reserviert.
        var ids = await context.Database.SqlQuery<Guid>($"""
            UPDATE "PushDelivery" SET "NextAttemptAt" = {until}
            WHERE "Id" = (
                SELECT "Id" FROM "PushDelivery"
                WHERE "Status" = 'Pending' AND "NextAttemptAt" <= {nowUtc}
                ORDER BY "NextAttemptAt" LIMIT 1
                FOR UPDATE SKIP LOCKED)
            RETURNING "Id" AS "Value"
            """).ToListAsync(cancellationToken);

        return ids.Count == 0
            ? null
            : await context.PushDeliveries.Include(p => p.Device).FirstOrDefaultAsync(p => p.Id == ids[0], cancellationToken);
    }

    public async Task SaveAsync(PushDelivery delivery, CancellationToken cancellationToken = default)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Gerät oder Hinweis wurde während des Versands gelöscht; der Auftrag ist damit weg.
            context.Entry(delivery).State = EntityState.Detached;
        }
    }
}
