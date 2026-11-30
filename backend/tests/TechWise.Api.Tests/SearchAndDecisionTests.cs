using System.Net.Http.Json;
using System.Text.Json;

namespace TechWise.Api.Tests;

/// <summary>
/// Proves that requirement extraction, filtering, and decision scoring are deterministic and
/// executed by the backend from stored facts.
/// </summary>
[Collection("sqlserver")]
public sealed class SearchAndDecisionTests(SqlServerFixture fixture)
{
    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    [Fact]
    public async Task Intent_search_extracts_structured_requirements_before_filtering()
    {
        var response = await fixture.Client.PostAsJsonAsync("/api/v1/search", new
        {
            text = "gaming laptop RTX >= 3050 16GB RAM 2K display under 45000",
            page = 1,
            pageSize = 20
        });

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);

        var body = await ReadAsync(response);
        var requirements = body.GetProperty("interpretation").GetProperty("requirements");

        Assert.Equal(16, requirements.GetProperty("minRamGb").GetInt32());
        Assert.Equal(45000m, requirements.GetProperty("maxPrice").GetDecimal());
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("executedBy").GetString()));

        var terms = body.GetProperty("interpretation").GetProperty("interpretedTerms").EnumerateArray().ToList();
        Assert.Contains(terms, term => term.GetProperty("term").GetString()!.Contains("3050", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Impossible_constraints_return_no_results_instead_of_guessing()
    {
        var response = await fixture.Client.PostAsJsonAsync("/api/v1/search", new
        {
            text = "smartphone with 128GB RAM under 100",
            page = 1,
            pageSize = 10
        });

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);

        var body = await ReadAsync(response);
        Assert.Equal(0, body.GetProperty("results").GetProperty("total").GetInt32());
    }

    private async Task<IReadOnlyList<string>> ProductIdsAsync(string category, int count)
    {
        using var catalogue = JsonDocument.Parse(
            await fixture.Client.GetStringAsync($"/api/v1/catalog/products?category={category}&page=1&pageSize={count}"));

        return catalogue.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("product").GetProperty("productId").GetString()!)
            .ToList();
    }

    private async Task<HttpClient> SignedInClientAsync()
    {
        var (token, _) = await fixture.RegisterAsync($"decision.{Guid.NewGuid():N}@techwise.test");
        var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task Decision_scores_are_repeatable_and_fully_traceable()
    {
        using var signedIn = await SignedInClientAsync();
        using var catalogue = JsonDocument.Parse(
            await fixture.Client.GetStringAsync("/api/v1/catalog/products?page=1&pageSize=4"));

        var ids = catalogue.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("product").GetProperty("productId").GetString())
            .ToList();

        Assert.True(ids.Count >= 2);

        var payload = new { candidateProductIds = ids, budgetMaximum = (decimal?)null };

        var first = await signedIn.PostAsJsonAsync("/api/v1/decision/evaluate", payload);
        Assert.Equal(System.Net.HttpStatusCode.OK, first.StatusCode);
        var firstBody = await ReadAsync(first);

        var second = await signedIn.PostAsJsonAsync("/api/v1/decision/evaluate", payload);
        var secondBody = await ReadAsync(second);

        var firstRanking = firstBody.GetProperty("candidates").EnumerateArray()
            .Select(item => (item.GetProperty("productId").GetString(), item.GetProperty("score").GetDecimal()))
            .ToList();
        var secondRanking = secondBody.GetProperty("candidates").EnumerateArray()
            .Select(item => (item.GetProperty("productId").GetString(), item.GetProperty("score").GetDecimal()))
            .ToList();

        Assert.Equal(firstRanking, secondRanking);
        Assert.Equal(1, firstBody.GetProperty("candidates")[0].GetProperty("rank").GetInt32());
        Assert.Equal(
            firstBody.GetProperty("candidates")[0].GetProperty("productId").GetString(),
            firstBody.GetProperty("recommendedProductId").GetString());

        Assert.False(string.IsNullOrWhiteSpace(firstBody.GetProperty("formula").GetString()));

        var breakdown = firstBody.GetProperty("candidates")[0].GetProperty("breakdown").EnumerateArray().ToList();
        Assert.NotEmpty(breakdown);
        Assert.All(breakdown, item => Assert.True(item.GetProperty("note").GetString() is not null));
    }

    [Fact]
    public async Task Budget_ceiling_is_reported_as_context_rather_than_silently_dropping_candidates()
    {
        using var signedIn = await SignedInClientAsync();
        using var catalogue = JsonDocument.Parse(
            await fixture.Client.GetStringAsync("/api/v1/catalog/products?page=1&pageSize=6&sort=price"));

        var ids = catalogue.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("product").GetProperty("productId").GetString())
            .ToList();

        var response = await signedIn.PostAsJsonAsync("/api/v1/decision/evaluate", new
        {
            candidateProductIds = ids,
            budgetMaximum = 1m
        });

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);

        var body = await ReadAsync(response);
        var candidates = body.GetProperty("candidates").EnumerateArray().ToList();
        var notes = body.GetProperty("notes").EnumerateArray().Select(note => note.GetString()).ToList();

        // The engine documents the ceiling as context and still ranks every supplied candidate;
        // it must state that clearly instead of pretending the constraint filtered them.
        Assert.Contains(notes, note => note is not null && note.Contains("Budget ceiling", StringComparison.Ordinal));
        Assert.Equal(ids.Count, candidates.Count);
    }

    [Fact]
    public async Task Decision_interview_uses_question_kinds_that_match_their_semantics()
    {
        using var signedIn = await SignedInClientAsync();
        var ids = await ProductIdsAsync("laptops", 3);
        Assert.True(ids.Count >= 2);

        var response = await signedIn.PostAsJsonAsync("/api/v1/decision/interview", new
        {
            candidateProductIds = ids,
            categoryCode = "laptops"
        });

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var body = await ReadAsync(response);
        var questions = body.GetProperty("questions").EnumerateArray()
            .ToDictionary(question => question.GetProperty("id").GetString()!);

        Assert.Equal("multiple", questions["usage"].GetProperty("kind").GetString());
        Assert.Equal(2, questions["usage"].GetProperty("maxSelections").GetInt32());
        Assert.Equal("single", questions["priority"].GetProperty("kind").GetString());
        Assert.Equal("range", questions["portability"].GetProperty("kind").GetString());
        Assert.Equal("text", questions["notes"].GetProperty("kind").GetString());

        // Compare must not ask for a budget or derive an allowed range from candidate prices.
        Assert.DoesNotContain("budget", questions.Keys);
        Assert.DoesNotContain("budgetCap", questions.Keys);
        Assert.DoesNotContain(questions.Values, question =>
        {
            var hint = question.GetProperty("hint").GetString();
            return hint is not null
                && hint.Contains("shortlist runs", StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public async Task Decision_recommendation_accepts_multi_select_and_semantic_answers()
    {
        using var signedIn = await SignedInClientAsync();
        var ids = await ProductIdsAsync("laptops", 3);
        Assert.True(ids.Count >= 2);

        var answers = new Dictionary<string, object>
        {
            ["usage"] = new[] { "programming", "design" },
            ["priority"] = "performance",
            ["portability"] = "2",
            ["budget"] = "45000",
            ["budgetCap"] = "true",
            ["notes"] = "Quiet keyboard matters"
        };

        var response = await signedIn.PostAsJsonAsync("/api/v1/decision/recommend", new
        {
            candidateProductIds = ids,
            categoryCode = "laptops",
            answers
        });

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var body = await ReadAsync(response);
        Assert.False(string.IsNullOrWhiteSpace(
            body.GetProperty("outcome").GetProperty("recommendedProductId").GetString()));
        Assert.True(body.GetProperty("weights").EnumerateObject().Any());
        var generatedBy = body.GetProperty("explanation").GetProperty("generatedBy").GetString();
        Assert.True(
            generatedBy is not null
                && (generatedBy.StartsWith("deterministic", StringComparison.Ordinal)
                    || generatedBy.StartsWith("ai-assisted", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Decision_recommendation_works_without_a_budget_answer()
    {
        using var signedIn = await SignedInClientAsync();
        var ids = await ProductIdsAsync("laptops", 3);
        Assert.True(ids.Count >= 2);

        var response = await signedIn.PostAsJsonAsync("/api/v1/decision/recommend", new
        {
            candidateProductIds = ids,
            categoryCode = "laptops",
            answers = new Dictionary<string, object>
            {
                ["usage"] = new[] { "programming" },
                ["priority"] = "battery",
                ["portability"] = "2",
                ["notes"] = "No budget question was asked"
            }
        });

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var body = await ReadAsync(response);
        var outcome = body.GetProperty("outcome");

        Assert.False(string.IsNullOrWhiteSpace(
            outcome.GetProperty("recommendedProductId").GetString()));
        Assert.DoesNotContain(
            outcome.GetProperty("notes").EnumerateArray(),
            note => note.GetString()?.Contains("Budget ceiling", StringComparison.Ordinal) == true);
    }

    [Fact]
    public async Task Catalog_and_compatibility_endpoints_are_available_to_anonymous_browsing()
    {
        var categories = await fixture.Client.GetAsync("/api/v1/catalog/categories");
        Assert.Equal(System.Net.HttpStatusCode.OK, categories.StatusCode);

        using var catalogue = JsonDocument.Parse(
            await fixture.Client.GetStringAsync("/api/v1/catalog/products?page=1&pageSize=1"));

        var productId = catalogue.RootElement.GetProperty("items")[0]
            .GetProperty("product").GetProperty("productId").GetString();

        var compatibility = await fixture.Client.GetAsync($"/api/v1/compatibility/product/{productId}");
        Assert.Equal(System.Net.HttpStatusCode.OK, compatibility.StatusCode);
    }
}
