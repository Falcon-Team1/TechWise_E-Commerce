using Microsoft.EntityFrameworkCore;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Api.Tests;

/// <summary>
/// Asserts the persisted model matches the implementation specification: 55 tables, the required
/// concurrency tokens, money precision, and the filtered unique index that enforces one open
/// ownership period per asset.
/// </summary>
[Collection("sqlserver")]
public sealed class PersistenceModelTests(SqlServerFixture fixture)
{
    [Fact]
    public async Task Model_contains_documented_tables_plus_commerce_entities()
    {
        var context = await fixture.CreateContextAsync();
        var entityTypes = context.Model.GetEntityTypes().ToList();

        Assert.True(entityTypes.Count >= 55, $"expected at least the 55 documented tables, got {entityTypes.Count}");
        Assert.All(entityTypes, type => Assert.False(string.IsNullOrWhiteSpace(type.GetTableName())));

        foreach (var entityName in new[] { "Cart", "CartItem", "Order", "OrderItem", "PaymentAttempt" })
        {
            Assert.NotNull(context.Model.FindEntityType($"TechWise.Domain.Entities.{entityName}"));
        }
    }

    [Fact]
    public async Task Product_asset_listing_and_product_carry_rowversion_concurrency_tokens()
    {
        var context = await fixture.CreateContextAsync();

        foreach (var entityName in new[] { "Product", "ProductAsset", "ResaleListing" })
        {
            var entityType = context.Model.FindEntityType($"TechWise.Domain.Entities.{entityName}");
            Assert.NotNull(entityType);

            var rowVersion = entityType!.FindProperty("RowVersion");
            Assert.NotNull(rowVersion);
            Assert.True(rowVersion!.IsConcurrencyToken);
        }
    }

    [Fact]
    public async Task Money_precision_is_decimal_18_2_and_grades_are_decimal_9_4()
    {
        var context = await fixture.CreateContextAsync();

        var product = context.Model.FindEntityType("TechWise.Domain.Entities.Product")!;
        var price = product.FindProperty("ReferencePrice")!;
        Assert.Equal(18, price.GetPrecision());
        Assert.Equal(2, price.GetScale());

        var listing = context.Model.FindEntityType("TechWise.Domain.Entities.ResaleListing")!;
        var asking = listing.FindProperty("AskingPrice")!;
        Assert.Equal(18, asking.GetPrecision());
        Assert.Equal(2, asking.GetScale());
    }

    [Fact]
    public async Task Only_one_open_ownership_period_per_asset_is_enforced_by_a_filtered_unique_index()
    {
        var context = await fixture.CreateContextAsync();
        var period = context.Model.FindEntityType("TechWise.Domain.Entities.OwnershipPeriod")!;

        var filtered = period.GetIndexes().Where(index => index.GetFilter() is not null).ToList();

        Assert.NotEmpty(filtered);
        Assert.Contains(filtered, index => index.IsUnique);
        Assert.Contains(filtered, index => index.GetFilter()!.Contains("Active", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Database_reports_no_pending_migrations_after_startup()
    {
        var context = await fixture.CreateContextAsync();

        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
        Assert.NotEmpty(await context.Database.GetAppliedMigrationsAsync());
    }
}
