using Microsoft.EntityFrameworkCore;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.Account;

/// <summary>
/// Server-side saved comparisons. The comparison itself is still built by the existing compare
/// endpoint; this service only stores which products the shopper shortlisted, in display order.
/// Ownership is part of every query predicate, so another user's row is indistinguishable from a
/// missing row.
/// </summary>
public sealed class SavedComparisonService(TechWiseDbContext context, TimeProvider timeProvider)
    : TechWise.Application.Account.ISavedComparisonService
{
    private const int MinimumProducts = 2;
    private const int MaximumProducts = 4;
    private const int MaximumNameLength = 200;

    public async Task<TechWise.Application.Account.SavedComparisonResult> SaveAsync(
        Guid userId,
        TechWise.Application.Account.SaveComparisonRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var name = (request.Name ?? string.Empty).Trim();

        if (name.Length is 0 or > MaximumNameLength)
        {
            return TechWise.Application.Account.SavedComparisonResult.Failed(
                "invalid_request",
                $"A comparison name between 1 and {MaximumNameLength} characters is required.");
        }

        var ids = request.ProductIds?.ToList() ?? [];

        if (ids.Count is < MinimumProducts or > MaximumProducts)
        {
            return TechWise.Application.Account.SavedComparisonResult.Failed(
                "invalid_request",
                $"Save between {MinimumProducts} and {MaximumProducts} products.");
        }

        if (ids.Distinct().Count() != ids.Count)
        {
            return TechWise.Application.Account.SavedComparisonResult.Failed(
                "invalid_request",
                "Each product can appear only once in a saved comparison.");
        }

        var products = await context.Products
            .AsNoTracking()
            .Include(product => product.Category)
            .Where(product => ids.Contains(product.ProductId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (products.Count != ids.Count)
        {
            return TechWise.Application.Account.SavedComparisonResult.Failed(
                "product_not_found",
                "One or more products in this comparison do not exist.");
        }

        if (products.Select(product => product.Category!.CategoryCode).Distinct(StringComparer.Ordinal).Count() > 1)
        {
            return TechWise.Application.Account.SavedComparisonResult.Failed(
                "category_mismatch",
                "A saved comparison must contain products from one category.");
        }

        var now = timeProvider.GetUtcNow();
        var saved = new SavedComparison
        {
            UserId = userId,
            Name = name,
            CreatedAt = now
        };

        var sequence = 1;

        foreach (var productId in ids)
        {
            saved.Items.Add(new SavedComparisonItem
            {
                DisplaySequence = sequence++,
                ProductId = productId
            });
        }

        context.SavedComparisons.Add(saved);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return TechWise.Application.Account.SavedComparisonResult.Ok(
            ToSummary(saved, products, ids));
    }

    public async Task<IReadOnlyList<TechWise.Application.Account.SavedComparisonSummary>> ListAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var saved = await context.SavedComparisons
            .AsNoTracking()
            .Where(comparison => comparison.UserId == userId)
            .Include(comparison => comparison.Items)
                .ThenInclude(item => item.Product!)
                    .ThenInclude(product => product.Category)
            .OrderByDescending(comparison => comparison.CreatedAt)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return saved
            .Select(comparison => ToSummary(comparison, null, null))
            .ToList();
    }

    public async Task<TechWise.Application.Account.SavedComparisonResult> GetAsync(
        Guid userId,
        Guid savedComparisonId,
        CancellationToken cancellationToken = default)
    {
        var saved = await context.SavedComparisons
            .AsNoTracking()
            .Where(comparison => comparison.UserId == userId && comparison.SavedComparisonId == savedComparisonId)
            .Include(comparison => comparison.Items)
                .ThenInclude(item => item.Product!)
                    .ThenInclude(product => product.Category)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return saved is null
            ? TechWise.Application.Account.SavedComparisonResult.Failed(
                "not_found",
                "The saved comparison was not found.")
            : TechWise.Application.Account.SavedComparisonResult.Ok(ToSummary(saved, null, null));
    }

    public async Task<TechWise.Application.Account.SavedComparisonResult> RenameAsync(
        Guid userId,
        Guid savedComparisonId,
        TechWise.Application.Account.RenameSavedComparisonRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var name = (request.Name ?? string.Empty).Trim();

        if (name.Length is 0 or > MaximumNameLength)
        {
            return TechWise.Application.Account.SavedComparisonResult.Failed(
                "invalid_request",
                $"A comparison name between 1 and {MaximumNameLength} characters is required.");
        }

        var saved = await FindOwnedAsync(userId, savedComparisonId, cancellationToken).ConfigureAwait(false);

        if (saved is null)
        {
            return TechWise.Application.Account.SavedComparisonResult.Failed(
                "not_found",
                "The saved comparison was not found.");
        }

        saved.Name = name;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return TechWise.Application.Account.SavedComparisonResult.Ok(ToSummary(saved, null, null));
    }

    public async Task<TechWise.Application.Account.SavedComparisonResult> DeleteAsync(
        Guid userId,
        Guid savedComparisonId,
        CancellationToken cancellationToken = default)
    {
        var saved = await FindOwnedAsync(userId, savedComparisonId, cancellationToken).ConfigureAwait(false);

        if (saved is null)
        {
            return TechWise.Application.Account.SavedComparisonResult.Failed(
                "not_found",
                "The saved comparison was not found.");
        }

        context.SavedComparisons.Remove(saved);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new TechWise.Application.Account.SavedComparisonResult(true, null);
    }

    private Task<SavedComparison?> FindOwnedAsync(
        Guid userId,
        Guid savedComparisonId,
        CancellationToken cancellationToken) =>
        context.SavedComparisons
            .Where(comparison => comparison.UserId == userId && comparison.SavedComparisonId == savedComparisonId)
            .Include(comparison => comparison.Items)
                .ThenInclude(item => item.Product!)
                    .ThenInclude(product => product.Category)
            .FirstOrDefaultAsync(cancellationToken);

    private static TechWise.Application.Account.SavedComparisonSummary ToSummary(
        SavedComparison saved,
        IReadOnlyList<Product>? loadedProducts,
        IReadOnlyList<Guid>? requestedOrder)
    {
        IReadOnlyList<SavedComparisonItem> items = saved.Items
            .OrderBy(item => item.DisplaySequence)
            .ToList();

        var byId = loadedProducts?.ToDictionary(product => product.ProductId) ?? [];

        var products = items
            .Select(item =>
            {
                var product = item.Product
                    ?? (byId.TryGetValue(item.ProductId, out var loaded) ? loaded : null);

                return new TechWise.Application.Account.SavedComparisonProduct(
                    item.ProductId,
                    product?.Name ?? "Unavailable product",
                    product?.BrandReference ?? string.Empty,
                    product?.Category?.CategoryCode ?? "unknown");
            })
            .ToList();

        // When a caller passed the request order, the stored sequence is authoritative, but the
        // returned list still keeps the order the user saved.
        if (requestedOrder is not null && products.Count == requestedOrder.Count)
        {
            var ordered = requestedOrder
                .Select(id => products.FirstOrDefault(product => product.ProductId == id))
                .Where(product => product is not null)
                .Select(product => product!)
                .ToList();

            if (ordered.Count == products.Count)
            {
                products = ordered;
            }
        }

        return new TechWise.Application.Account.SavedComparisonSummary(
            saved.SavedComparisonId,
            saved.Name,
            saved.CreatedAt,
            products);
    }
}
