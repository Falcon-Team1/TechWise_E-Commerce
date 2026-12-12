using Microsoft.Extensions.Logging.Abstractions;
using TechWise.Application.Abstractions.Ai;
using TechWise.Application.Decision;
using TechWise.Application.Search;
using TechWise.Infrastructure.Decision;

namespace TechWise.Api.Tests;

/// <summary>
/// Guards the two AI-powered journeys that replaced the deterministic-only versions: a proposed
/// search plan must be grounded in the live catalogue, and a proposed recommendation must be
/// grounded in the facts and answers that were actually supplied.
/// </summary>
public sealed class AiGroundedFlowTests
{
    private static readonly Guid FirstId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SecondId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static CatalogueSchema HeadphoneSchema() => new(
        [
            new CatalogueCategory(
                "headphones",
                "Headphones",
                8,
                [
                    new CatalogueField(
                        "Connectivity",
                        null,
                        "text",
                        null,
                        null,
                        ["1 x Bluetooth 4.1", "1 x 3.5mm Jack 1 x Bluetooth"],
                        ["1 x Bluetooth 4.1", "1 x 3.5mm Jack 1 x Bluetooth"]),
                    new CatalogueField(
                        "Type",
                        null,
                        "text",
                        null,
                        null,
                        ["Wireless (Bluetooth)", "Wired/Wireless (Bluetooth)"],
                        ["Wireless (Bluetooth)", "Wired/Wireless (Bluetooth)"]),
                    new CatalogueField(
                        "Driver Type",
                        null,
                        "text",
                        null,
                        null,
                        ["Dynamic"],
                        ["Dynamic"])
                ])
        ],
        ["Apple", "Acezone"]);

    private static AiSearchIntent Intent(params AiSearchCriterion[] filters) => new(
        "Headphones",
        null,
        null,
        null,
        filters,
        [],
        ["wired"],
        "Wired headphones.",
        0.9,
        "fake");

    [Fact]
    public void Text_filter_retargets_to_the_field_that_actually_records_the_value()
    {
        // The model guessed Connectivity, but only Type records a Wired value. The validator must
        // move the filter instead of returning zero products or inventing a value.
        var intent = Intent(new AiSearchCriterion(
            "Connectivity",
            "equals",
            "Wired",
            null,
            null,
            1,
            "wired connectivity"));

        var validated = AiSearchIntentValidator.Validate(intent, HeadphoneSchema());

        Assert.NotNull(validated);
        var filter = Assert.Single(validated!.HardFilters);
        Assert.Equal("Type", filter.Field);
        Assert.Equal("contains", filter.Operator);
        Assert.Equal("Wired", filter.TextValue);
    }

    [Fact]
    public void Equals_is_downgraded_when_the_exact_free_text_value_is_not_recorded()
    {
        var intent = Intent(new AiSearchCriterion(
            "Type",
            "equals",
            "Wired",
            null,
            null,
            1,
            "wired type"));

        var validated = AiSearchIntentValidator.Validate(intent, HeadphoneSchema());

        Assert.NotNull(validated);
        var filter = Assert.Single(validated!.HardFilters);
        Assert.Equal("Type", filter.Field);
        Assert.Equal("contains", filter.Operator);
    }

    [Fact]
    public void Hallucinated_category_rejects_the_whole_plan()
    {
        var intent = new AiSearchIntent(
            "spaceships",
            null,
            null,
            null,
            [new AiSearchCriterion("Type", "contains", "Wired", null, null, 1, "wired")],
            [],
            [],
            "Spaceships.",
            0.5,
            "fake");

        Assert.Null(AiSearchIntentValidator.Validate(intent, HeadphoneSchema()));
    }

    [Fact]
    public void Unknown_field_is_dropped_but_the_plan_still_runs()
    {
        var intent = Intent(new AiSearchCriterion(
            "Warp Drive",
            "contains",
            "Warp 9",
            null,
            null,
            1,
            "hallucinated field"));

        var validated = AiSearchIntentValidator.Validate(intent, HeadphoneSchema());

        Assert.NotNull(validated);
        Assert.Empty(validated!.HardFilters);
        Assert.Equal("headphones", validated.CategoryCode);
    }

    [Fact]
    public void Keywords_only_plan_cannot_change_the_result_set()
    {
        // "quiet washing machine" has no matching field or category in the live catalogue. Keywords
        // only add a ranking bonus, so this plan must not be reported as an AI-filtered search.
        var plan = new ValidatedAiSearch(
            null,
            null,
            null,
            null,
            [],
            [],
            ["quiet", "washing machine", "family"],
            "A quiet washing machine for a family.",
            0.6,
            "fake");

        Assert.False(plan.HasStructuralSignal);
    }

    [Fact]
    public void Category_or_fact_filter_gives_the_plan_a_structural_signal()
    {
        var byCategory = new ValidatedAiSearch(
            "headphones", null, null, null, [], [], [], "Headphones.", 0.9, "fake");
        var byFilter = new ValidatedAiSearch(
            null, null, null, null,
            [new AiSearchCriterion("Type", "contains", "Wired", null, null, 1, "wired")],
            [], ["wired"], "Wired headphones.", 0.9, "fake");

        Assert.True(byCategory.HasStructuralSignal);
        Assert.True(byFilter.HasStructuralSignal);
    }

    private static IReadOnlyList<CandidateSpec> Candidates() =>
    [
        new CandidateSpec(
            FirstId,
            "Product A",
            "Apple",
            499.00m,
            "GBP",
            "headphones",
            [new CandidateFact("Battery", "30"), new CandidateFact("Weight", "386.2")]),
        new CandidateSpec(
            SecondId,
            "Product B",
            "Acezone",
            199.99m,
            "GBP",
            "headphones",
            [new CandidateFact("Battery", "15"), new CandidateFact("Weight", "270")])
    ];

    private static IReadOnlyList<InterviewQuestion> Questions() =>
    [
        new InterviewQuestion(
            "q1",
            "Which design do you prefer?",
            InterviewQuestionKinds.Single,
            [
                new InterviewOption("fixed", "Fixed design"),
                new InterviewOption("foldable", "Foldable design")
            ]),
        new InterviewQuestion(
            "q2",
            "Do you need a wired jack?",
            InterviewQuestionKinds.Boolean,
            [
                new InterviewOption("yes", "Yes"),
                new InterviewOption("no", "No")
            ]),
        new InterviewQuestion(
            "q3",
            "How important is battery life?",
            InterviewQuestionKinds.Range,
            [],
            Min: 0,
            Max: 10,
            Step: 1)
    ];

    private sealed class FakeAi(string? content) : IAiInterpretationService
    {
        public string ProviderName => "fake-provider";

        public string ModelName => "fake-model";

        public bool IsConfigured => true;

        public Task<string?> CompleteAsync(
            string systemPrompt,
            string userPrompt,
            CancellationToken cancellationToken = default,
            int? maxTokens = null,
            double? temperature = null) =>
            Task.FromResult(content);
    }

    [Fact]
    public void Json_extractor_prefers_the_answer_over_an_earlier_example()
    {
        var content = """
        Reasoning: the shape is {"category":null} but I should answer.
        Final answer:
        ```json
        {"category":"Headphones","hardFilters":[{"field":"Type","operator":"contains","textValue":"Wired"}],"keywords":["wired"],"summary":"Wired headphones."}
        ```
        """;

        var extracted = AiJsonExtractor.Extract(content, "category", "hardFilters", "keywords", "summary");

        Assert.Contains("\"hardFilters\"", extracted);
        Assert.Contains("Wired headphones", extracted);
    }

    [Fact]
    public void Json_extractor_skips_a_malformed_object_before_the_answer()
    {
        var content = """
        { not json at all }
        {"recommendedProductId":"22222222-2222-2222-2222-222222222222","summary":"Answer","why":["Because."]}
        """;

        var extracted = AiJsonExtractor.Extract(content, "recommendedProductId", "summary", "why");

        Assert.Contains("recommendedProductId", extracted);
        Assert.Contains("Because.", extracted);
    }

    [Fact]
    public async Task Recommendation_is_accepted_when_every_number_is_grounded()
    {
        var content = $$"""
        {
          "recommendedProductId": "{{SecondId}}",
          "recommendedProductName": "Product B",
          "confidence": 0.8,
          "scores": [
            { "productId": "{{FirstId}}", "score": 0.3 },
            { "productId": "{{SecondId}}", "score": 0.8 }
          ],
          "summary": "Product B fits the answers better at 199.99.",
          "why": [ "It costs 199.99, well below the other option." ],
          "tradeOffs": [ "Product A records 30 hours of battery." ],
          "alternative": "Product A"
        }
        """;

        var advisor = new AiComparisonAdvisor(new FakeAi(content), NullLogger<AiComparisonAdvisor>.Instance);

        var recommendation = await advisor.RecommendAsync(
            "headphones",
            Candidates(),
            Questions(),
            new Dictionary<string, string> { ["q1"] = "fixed", ["q2"] = "no" });

        Assert.NotNull(recommendation);
        Assert.Equal(SecondId, recommendation!.ProductId);
        Assert.Equal("Product B", recommendation.ProductName);
        Assert.Equal(0.8m, recommendation.Scores[SecondId]);
        Assert.Single(recommendation.Why);
    }

    [Fact]
    public async Task Recommendation_is_rejected_when_prose_invents_a_number()
    {
        var content = $$"""
        {
          "recommendedProductId": "{{SecondId}}",
          "recommendedProductName": "Product B",
          "confidence": 0.8,
          "scores": [
            { "productId": "{{FirstId}}", "score": 0.3 },
            { "productId": "{{SecondId}}", "score": 0.8 }
          ],
          "summary": "Product B costs 1234.56 and is the better fit.",
          "why": [ "It is cheaper." ],
          "tradeOffs": [],
          "alternative": null
        }
        """;

        var advisor = new AiComparisonAdvisor(new FakeAi(content), NullLogger<AiComparisonAdvisor>.Instance);

        var recommendation = await advisor.RecommendAsync(
            "headphones",
            Candidates(),
            Questions(),
            new Dictionary<string, string> { ["q1"] = "fixed" });

        Assert.Null(recommendation);
    }

    [Fact]
    public async Task Recommendation_accepts_a_recorded_price_rounded_to_a_whole_number()
    {
        var content = $$"""
        {
          "recommendedProductId": "{{SecondId}}",
          "recommendedProductName": "Product B",
          "confidence": 0.8,
          "scores": [
            { "productId": "{{FirstId}}", "score": 0.3 },
            { "productId": "{{SecondId}}", "score": 0.8 }
          ],
          "summary": "Product B fits the answers at around 200.",
          "why": [ "It is the cheaper option." ],
          "tradeOffs": [],
          "alternative": "Product A"
        }
        """;

        var advisor = new AiComparisonAdvisor(new FakeAi(content), NullLogger<AiComparisonAdvisor>.Instance);

        var recommendation = await advisor.RecommendAsync(
            "headphones",
            Candidates(),
            Questions(),
            new Dictionary<string, string> { ["q1"] = "fixed" });

        Assert.NotNull(recommendation);
        Assert.Equal(SecondId, recommendation!.ProductId);
    }

    [Fact]
    public async Task Recommendation_is_rejected_when_the_product_is_not_a_candidate()
    {
        var content = """
        {
          "recommendedProductId": "33333333-3333-3333-3333-333333333333",
          "recommendedProductName": "Product Z",
          "confidence": 0.8,
          "scores": [],
          "summary": "Product Z wins.",
          "why": [ "It is a product." ],
          "tradeOffs": [],
          "alternative": null
        }
        """;

        var advisor = new AiComparisonAdvisor(new FakeAi(content), NullLogger<AiComparisonAdvisor>.Instance);

        var recommendation = await advisor.RecommendAsync(
            "headphones",
            Candidates(),
            Questions(),
            new Dictionary<string, string>());

        Assert.Null(recommendation);
    }

    [Fact]
    public async Task Question_generation_keeps_only_valid_grounded_questions()
    {
        var content = """
        {
          "analysis": { "summary": "Two real differences.", "keyDifferences": [ "Design", "Battery" ] },
          "questions": [
            {
              "id": "q1",
              "prompt": "Do you prefer a fixed or foldable design?",
              "kind": "single",
              "options": [
                { "value": "fixed", "label": "Fixed design" },
                { "value": "foldable", "label": "Foldable design" }
              ]
            },
            {
              "id": "q2",
              "prompt": "Is a wired jack important to you?",
              "kind": "boolean",
              "options": [
                { "value": "yes", "label": "Yes" },
                { "value": "no", "label": "No" }
              ]
            },
            {
              "id": "q3",
              "prompt": "How much does battery life matter?",
              "kind": "range",
              "min": 0,
              "max": 10,
              "step": 1
            },
            {
              "id": "q4",
              "prompt": "Broken",
              "kind": "single",
              "options": [ { "value": "only_one", "label": "Only one option" } ]
            }
          ],
          "closingNote": "Answer honestly."
        }
        """;

        var advisor = new AiComparisonAdvisor(new FakeAi(content), NullLogger<AiComparisonAdvisor>.Instance);

        var questions = await advisor.GenerateQuestionsAsync("headphones", Candidates());

        Assert.NotNull(questions);
        Assert.Equal(3, questions!.Count);
        Assert.Equal("fixed", questions[0].Options[0].Value);
        Assert.Equal(0m, questions[2].Min);
        Assert.Equal(10m, questions[2].Max);
    }

    [Fact]
    public async Task Question_generation_rejects_a_payload_with_too_few_valid_questions()
    {
        var content = """
        {
          "questions": [
            {
              "id": "q1",
              "prompt": "Only one usable question here?",
              "kind": "single",
              "options": [
                { "value": "a", "label": "A" },
                { "value": "b", "label": "B" }
              ]
            }
          ],
          "closingNote": "Answer honestly."
        }
        """;

        var advisor = new AiComparisonAdvisor(new FakeAi(content), NullLogger<AiComparisonAdvisor>.Instance);

        Assert.Null(await advisor.GenerateQuestionsAsync("headphones", Candidates()));
    }
}
