
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Ordering.Infrastructure.Data.Interceptors
{
    public class AuditableEntityInterceptor : SaveChangesInterceptor
    {
        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            updateEntities(eventData.Context);

            return base.SavingChanges(eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            updateEntities(eventData.Context);

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        private void updateEntities(DbContext? context)
        {
            if (context == null) return;

            var now = DateTime.UtcNow;
            var user = "system"; // Replace with actual user context retrieval

            foreach (var entry in context.ChangeTracker.Entries<IEntity>())
            {
                if (entry.State == EntityState.Added)
                {
                    entry.Entity.CreatedAt = now;
                    entry.Entity.CreatedBy = user;
                }
                if (entry.State == EntityState.Added ||entry.State == EntityState.Modified || entry.HasChangedOwnedEntities())
                {
                    entry.Entity.LastModified = now;
                    entry.Entity.LastModifiedBy = user;
                }
            }
        }


    }
}

public static class Extensions
{
    public static bool HasChangedOwnedEntities(this Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry) =>
     entry.References.Any(r =>
                                 r.TargetEntry != null &&
                                 r.TargetEntry.Metadata.IsOwned() &&
                                 (r.TargetEntry.State == EntityState.Added || r.TargetEntry.State == EntityState.Modified));
}