using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TechWise.Domain.Entities;

namespace TechWise.Api.Tests;

/// <summary>
/// Phase 6: the reserved tables are runtime features, not schema leftovers. Each test drives the
/// real HTTP API and then reads the same seeded SQL Server database to prove the row was written,
/// while the ownership tests prove a second user cannot read or mutate it.
/// </summary>
[Collection("sqlserver")]
public sealed class Phase6ReservedTableTests(SqlServerFixture fixture)
{
    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    private async Task<(HttpClient Client, Guid UserId)> SignedInClientAsync()
    {
        var (token, id) = await fixture.RegisterAsync($"phase6.{Guid.NewGuid():N}@techwise.test");

        var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (client, id);
    }

    private async Task<IReadOnlyList<Guid>> ProductIdsAsync(string category, int count)
    {
        using var catalogue = JsonDocument.Parse(
            await fixture.Client.GetStringAsync($"/api/v1/catalog/products?category={category}&page=1&pageSize={count}"));

        return catalogue.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => Guid.Parse(item.GetProperty("product").GetProperty("productId").GetString()!))
            .ToList();
    }

    [Fact]
    public async Task Saved_comparisons_are_written_read_renamed_and_deleted_with_ownership()
    {
        var (owner, ownerId) = await SignedInClientAsync();
        using var ownerLifetime = owner;
        var (other, _) = await SignedInClientAsync();
        using var otherLifetime = other;

        var laptops = await ProductIdsAsync("laptops", 2);
        Assert.True(laptops.Count >= 2, "The fixture must seed at least two laptops.");

        var created = await owner.PostAsJsonAsync("/api/v1/comparisons/saved", new
        {
            name = "My shortlist",
            productIds = laptops
        });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdBody = await ReadAsync(created);
        var id = Guid.Parse(createdBody.GetProperty("savedComparisonId").GetString()!);
        Assert.Equal("My shortlist", createdBody.GetProperty("name").GetString());
        Assert.Equal(2, createdBody.GetProperty("products").GetArrayLength());

        // The items table is not an afterthought: both rows were written with display order.
        var db = await fixture.CreateContextAsync();
        var items = await db.SavedComparisonItems
            .Where(item => item.SavedComparisonId == id)
            .OrderBy(item => item.DisplaySequence)
            .ToListAsync();
        Assert.Equal(laptops, items.Select(item => item.ProductId));
        Assert.Equal(new[] { 1, 2 }, items.Select(item => item.DisplaySequence));
        Assert.True(await db.SavedComparisons.AnyAsync(
            comparison => comparison.SavedComparisonId == id && comparison.UserId == ownerId));

        var list = await owner.GetAsync("/api/v1/comparisons/saved");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Contains(
            (await ReadAsync(list)).EnumerateArray(),
            item => item.GetProperty("savedComparisonId").GetString() == id.ToString());

        var opened = await owner.GetAsync($"/api/v1/comparisons/saved/{id}");
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);

        var renamed = await owner.PatchAsJsonAsync($"/api/v1/comparisons/saved/{id}", new { name = "Renamed shortlist" });
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal("Renamed shortlist", (await ReadAsync(renamed)).GetProperty("name").GetString());

        // A second user cannot see, open, rename, or delete the first user's row.
        var otherList = await ReadAsync(await other.GetAsync("/api/v1/comparisons/saved"));
        Assert.DoesNotContain(otherList.EnumerateArray(), item => item.GetProperty("savedComparisonId").GetString() == id.ToString());
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/v1/comparisons/saved/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/v1/comparisons/saved/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PatchAsJsonAsync($"/api/v1/comparisons/saved/{id}", new { name = "Hijacked" })).StatusCode);

        // The row still exists for its owner after the failed cross-user mutations.
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/v1/comparisons/saved/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/v1/comparisons/saved/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/v1/comparisons/saved/{id}")).StatusCode);

        // A saved comparison still requires real products from one category.
        var phones = await ProductIdsAsync("smartphones", 1);
        Assert.NotEmpty(phones);

        var mixed = await owner.PostAsJsonAsync("/api/v1/comparisons/saved", new
        {
            name = "Mixed",
            productIds = new[] { laptops[0], phones[0] }
        });
        Assert.Equal(HttpStatusCode.BadRequest, mixed.StatusCode);
        Assert.Equal("category_mismatch", (await ReadAsync(mixed)).GetProperty("code").GetString());

        var missing = await owner.PostAsJsonAsync("/api/v1/comparisons/saved", new
        {
            name = "Missing",
            productIds = new[] { Guid.NewGuid(), Guid.NewGuid() }
        });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);

        // The delete removed the row from the database instead of hiding it client-side.
        Assert.False(await db.SavedComparisons.AnyAsync(comparison => comparison.SavedComparisonId == id));
        Assert.False(await db.SavedComparisonItems.AnyAsync(item => item.SavedComparisonId == id));
    }

    [Fact]
    public async Task Preferences_are_created_on_first_access_validated_and_user_scoped()
    {
        var (owner, ownerId) = await SignedInClientAsync();
        using var ownerLifetime = owner;
        var (other, _) = await SignedInClientAsync();
        using var otherLifetime = other;

        var initial = await owner.GetAsync("/api/v1/me/preferences");
        Assert.Equal(HttpStatusCode.OK, initial.StatusCode);

        var initialBody = await ReadAsync(initial);
        Assert.Equal(JsonValueKind.Null, initialBody.GetProperty("defaultCategoryCode").ValueKind);
        Assert.Equal(JsonValueKind.Null, initialBody.GetProperty("preferredCurrencyCode").ValueKind);
        Assert.False(initialBody.GetProperty("onboardingCompleted").GetBoolean());
        Assert.Equal("light", initialBody.GetProperty("theme").GetString());
        Assert.Equal(0, initialBody.GetProperty("filterPresets").GetArrayLength());

        // First access stored the documented defaults rather than returning an invented view.
        var db = await fixture.CreateContextAsync();
        Assert.True(await db.UserPreferences.CountAsync(preference => preference.UserId == ownerId) >= 6);

        var updated = await owner.PutAsJsonAsync("/api/v1/me/preferences", new
        {
            defaultCategoryCode = "laptops",
            preferredCurrencyCode = "egp",
            onboardingCompleted = true,
            filterPresets = new[]
            {
                new { categoryCode = "laptops", query = "brand=Lenovo&attr=ram_gb:min:16" }
            }
        });

        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var updatedBody = await ReadAsync(updated);
        Assert.Equal("laptops", updatedBody.GetProperty("defaultCategoryCode").GetString());
        Assert.Equal("EGP", updatedBody.GetProperty("preferredCurrencyCode").GetString());
        Assert.True(updatedBody.GetProperty("onboardingCompleted").GetBoolean());
        Assert.Equal(1, updatedBody.GetProperty("filterPresets").GetArrayLength());
        Assert.Equal("brand=Lenovo&attr=ram_gb:min:16", updatedBody.GetProperty("filterPresets")[0].GetProperty("query").GetString());

        var reread = await ReadAsync(await owner.GetAsync("/api/v1/me/preferences"));
        Assert.Equal("laptops", reread.GetProperty("defaultCategoryCode").GetString());

        // Validation rejects values that would break the catalogue or the contract.
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await owner.PutAsJsonAsync("/api/v1/me/preferences", new { defaultCategoryCode = "not_a_category" })).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await owner.PutAsJsonAsync("/api/v1/me/preferences", new { preferredCurrencyCode = "E" })).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await owner.PutAsJsonAsync("/api/v1/me/preferences", new { theme = "neon" })).StatusCode);

        // The dark theme is a real, persisted choice; `system` follows the operating system.
        var darkTheme = await owner.PutAsJsonAsync("/api/v1/me/preferences", new { theme = "dark" });
        Assert.Equal(HttpStatusCode.OK, darkTheme.StatusCode);
        Assert.Equal("dark", (await ReadAsync(darkTheme)).GetProperty("theme").GetString());
        Assert.Equal("system", (await ReadAsync(await owner.PutAsJsonAsync("/api/v1/me/preferences", new { theme = "system" }))).GetProperty("theme").GetString());
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await owner.PutAsJsonAsync("/api/v1/me/preferences", new
            {
                filterPresets = new[] { new { categoryCode = "laptops", query = "?not-a-normalised-query" } }
            })).StatusCode);

        // Preferences never leak across users.
        var otherBody = await ReadAsync(await other.GetAsync("/api/v1/me/preferences"));
        Assert.Equal(JsonValueKind.Null, otherBody.GetProperty("defaultCategoryCode").ValueKind);
        Assert.False(otherBody.GetProperty("onboardingCompleted").GetBoolean());
        Assert.Equal(0, otherBody.GetProperty("filterPresets").GetArrayLength());

        // Clearing the presets is a real write, not a client-only hide.
        var cleared = await owner.PutAsJsonAsync("/api/v1/me/preferences", new { filterPresets = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.OK, cleared.StatusCode);
        Assert.Equal(0, (await ReadAsync(cleared)).GetProperty("filterPresets").GetArrayLength());
    }

    [Fact]
    public async Task Decision_sessions_persist_candidate_assets_and_are_owner_scoped()
    {
        var (owner, _) = await SignedInClientAsync();
        using var ownerLifetime = owner;
        var (other, _) = await SignedInClientAsync();
        using var otherLifetime = other;

        var laptops = await ProductIdsAsync("laptops", 2);
        Assert.True(laptops.Count >= 2);

        var assetId = await fixture.RegisterAssetAsync(owner.DefaultRequestHeaders.Authorization!.Parameter!);

        // The registered asset is one of the user's real units; its product becomes a candidate.
        using var assets = JsonDocument.Parse(await owner.GetStringAsync("/api/v1/ownership/assets"));
        var assetProductId = Guid.Parse(assets.RootElement[0].GetProperty("productId").GetString()!);

        var candidateIds = new List<Guid> { assetProductId };
        candidateIds.AddRange(laptops.Where(id => id != assetProductId).Take(2 - candidateIds.Count));
        Assert.Equal(2, candidateIds.Distinct().Count());

        var evaluated = await owner.PostAsJsonAsync("/api/v1/decision/evaluate", new
        {
            candidateProductIds = candidateIds,
            candidateAssetIds = new[] { assetId }
        });

        Assert.Equal(HttpStatusCode.OK, evaluated.StatusCode);

        var history = await ReadAsync(await owner.GetAsync("/api/v1/decisions/history"));
        var session = history.EnumerateArray().First();
        var sessionId = Guid.Parse(session.GetProperty("decisionRequestId").GetString()!);
        Assert.True(session.GetProperty("candidateCount").GetInt32() >= 2);

        var detail = await ReadAsync(await owner.GetAsync($"/api/v1/decisions/history/{sessionId}"));
        Assert.NotEqual(0, detail.GetProperty("ranking").GetArrayLength());

        var assetCandidate = detail.GetProperty("candidates").EnumerateArray()
            .First(item => item.GetProperty("productId").GetString() == assetProductId.ToString());
        Assert.Contains(
            assetCandidate.GetProperty("productAssetIds").EnumerateArray(),
            item => item.GetString() == assetId.ToString());

        // The same rows cannot be read by a different user.
        var otherHistory = await ReadAsync(await other.GetAsync("/api/v1/decisions/history"));
        Assert.DoesNotContain(otherHistory.EnumerateArray(), item => item.GetProperty("decisionRequestId").GetString() == sessionId.ToString());
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/v1/decisions/history/{sessionId}")).StatusCode);

        // An asset owned by someone else is rejected rather than recorded as a candidate.
        var foreignAssetId = await fixture.RegisterAssetAsync(other.DefaultRequestHeaders.Authorization!.Parameter!);
        var rejected = await owner.PostAsJsonAsync("/api/v1/decision/evaluate", new
        {
            candidateProductIds = candidateIds,
            candidateAssetIds = new[] { foreignAssetId }
        });
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);

        // DecisionRequestCandidateAssets is written in the same transaction as the decision request.
        var db = await fixture.CreateContextAsync();
        var stored = await db.DecisionRequestCandidateAssets
            .Where(candidate => candidate.DecisionRequestId == sessionId)
            .ToListAsync();
        Assert.Single(stored);
        Assert.Equal(assetId, stored[0].ProductAssetId);
    }
}
