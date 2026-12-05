using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Caching;
using DonationHub.Application.Common.Exceptions;
using DonationHub.Domain.Campaigns;
using DonationHub.Domain.Categories;
using DonationHub.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace DonationHub.Infrastructure.Persistence;

internal sealed class UnitOfWork(
    AppDbContext context, IDomainEventDispatcher dispatcher, ICacheService cache) : IUnitOfWork
{
    public async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        var changed = context.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(e => e.Entity)
            .ToList();

        var campaignIds = changed.OfType<Campaign>().Select(c => c.Id).Distinct().ToList();
        var categoriesChanged = changed.OfType<Category>().Any();

        int rows;
        try
        {
            rows = await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyException(ex);   
        }

        await InvalidateCachesAsync(campaignIds, categoriesChanged);

        var entities = context.ChangeTracker.Entries<Entity>()
            .Select(e => e.Entity)
            .Where(e => e.DomainEvents.Count > 0)
            .ToList();

        var events = entities.SelectMany(e => e.DomainEvents).ToList();
        entities.ForEach(e => e.ClearDomainEvents());

        if (events.Count > 0)
            await dispatcher.DispatchAsync(events, ct);

        return rows;
    }

    public void ClearChanges() => context.ChangeTracker.Clear();

    private async Task InvalidateCachesAsync(IReadOnlyList<Guid> campaignIds, bool categoriesChanged)
    {
        if (campaignIds.Count > 0)
        {
            await cache.InvalidateAsync(CacheKeys.CampaignsGroup, CancellationToken.None);

            foreach (var id in campaignIds)
                await cache.InvalidateAsync(CacheKeys.CampaignGroup(id), CancellationToken.None);
        }

        if (categoriesChanged)
            await cache.InvalidateAsync(CacheKeys.CategoriesGroup, CancellationToken.None);
    }
}