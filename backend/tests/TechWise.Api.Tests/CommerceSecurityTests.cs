using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using TechWise.Application.Commerce;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Commerce;

namespace TechWise.Api.Tests;

/// <summary>
/// Regression coverage for the server-authoritative payment and ownership boundary. These tests
/// would have caught client-controlled payment success, duplicate checkout, and premature COD
/// ownership.
/// </summary>
[Collection("sqlserver")]
public sealed class CommerceSecurityTests(SqlServerFixture fixture)
{
    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        string token,
        object? body = null)
    {
        var request = new HttpRequestMessage(method, path)
        {
            Headers = { Authorization = new AuthenticationHeaderValue("Bearer", token) }
        };

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await fixture.Client.SendAsync(request);
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    private async Task<string> FirstProductIdAsync()
    {
        using var catalogue = JsonDocument.Parse(
            await fixture.Client.GetStringAsync("/api/v1/catalog/products?page=1&pageSize=1"));

        return catalogue.RootElement.GetProperty("items")[0]
            .GetProperty("product").GetProperty("productId").GetString()!;
    }

    private async Task<(string Token, string ProductId)> BuyerWithCartItemAsync()
    {
        var (token, _) = await fixture.RegisterAsync($"secure.{Guid.NewGuid():N}@techwise.test");
        var productId = await FirstProductIdAsync();

        var add = await SendAsync(HttpMethod.Post, "/api/v1/commerce/cart/items", token, new
        {
            productId = Guid.Parse(productId),
            quantity = 1
        });
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);

        return (token, productId);
    }

    private static object CheckoutBody(
        string key,
        string method = "Online",
        string outcome = "success") => new
        {
            idempotencyKey = key,
            paymentMethodCode = method,
            deliveryAddress = "12 Security Road, Cairo, Egypt",
            simulatedOutcome = outcome
        };

    [Fact]
    public async Task Duplicate_checkout_key_replays_order_without_duplicate_ownership()
    {
        var (token, productId) = await BuyerWithCartItemAsync();
        var key = $"idem-{Guid.NewGuid():N}";

        var first = await SendAsync(HttpMethod.Post, "/api/v1/commerce/checkout", token, CheckoutBody(key));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var firstBody = await ReadAsync(first);
        var orderId = firstBody.GetProperty("order").GetProperty("orderId").GetString();
        Assert.True(firstBody.GetProperty("ownershipCreated").GetBoolean());
        Assert.False(firstBody.GetProperty("replayed").GetBoolean());

        var replay = await SendAsync(HttpMethod.Post, "/api/v1/commerce/checkout", token, CheckoutBody(key));
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        var replayBody = await ReadAsync(replay);
        Assert.Equal(orderId, replayBody.GetProperty("order").GetProperty("orderId").GetString());
        Assert.True(replayBody.GetProperty("replayed").GetBoolean());

        var assets = await ReadAsync(await SendAsync(HttpMethod.Get, "/api/v1/ownership/assets", token));
        Assert.Single(
            assets.EnumerateArray(),
            asset => asset.GetProperty("productId").GetString() == productId);
    }

    [Fact]
    public async Task Cash_delivery_creates_ownership_only_after_backend_confirmation()
    {
        var (token, _) = await BuyerWithCartItemAsync();
        var key = $"cod-{Guid.NewGuid():N}";

        var checkout = await SendAsync(
            HttpMethod.Post,
            "/api/v1/commerce/checkout",
            token,
            CheckoutBody(key, "CashOnDelivery"));
        Assert.Equal(HttpStatusCode.OK, checkout.StatusCode);
        var body = await ReadAsync(checkout);
        Assert.Equal("Confirmed", body.GetProperty("order").GetProperty("statusCode").GetString());
        Assert.Equal("Pending", body.GetProperty("payment").GetProperty("statusCode").GetString());
        Assert.False(body.GetProperty("ownershipCreated").GetBoolean());
        Assert.True(body.GetProperty("requiresDeliveryConfirmation").GetBoolean());
        var orderId = body.GetProperty("order").GetProperty("orderId").GetString()!;

        var orders = await ReadAsync(await SendAsync(HttpMethod.Get, "/api/v1/commerce/orders", token));
        Assert.Contains(orderId, orders.EnumerateArray().Select(order => order.GetProperty("orderId").GetString()));

        var (intruder, _) = await fixture.RegisterAsync($"codintruder.{Guid.NewGuid():N}@techwise.test");
        var forbidden = await SendAsync(
            HttpMethod.Post,
            $"/api/v1/commerce/orders/{orderId}/confirm-delivery",
            intruder);
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);

        var confirmed = await SendAsync(
            HttpMethod.Post,
            $"/api/v1/commerce/orders/{orderId}/confirm-delivery",
            token);
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        var confirmedBody = await ReadAsync(confirmed);
        Assert.Equal("Paid", confirmedBody.GetProperty("order").GetProperty("statusCode").GetString());
        Assert.True(confirmedBody.GetProperty("ownershipCreated").GetBoolean());

        var repeat = await SendAsync(
            HttpMethod.Post,
            $"/api/v1/commerce/orders/{orderId}/confirm-delivery",
            token);
        Assert.Equal(HttpStatusCode.OK, repeat.StatusCode);
        Assert.True((await ReadAsync(repeat)).GetProperty("replayed").GetBoolean());

        var assets = await ReadAsync(await SendAsync(HttpMethod.Get, "/api/v1/ownership/assets", token));
        Assert.Single(assets.EnumerateArray());
    }

    [Fact]
    public async Task Another_user_cannot_record_usage_for_an_asset()
    {
        var (owner, _) = await fixture.RegisterAsync($"usageowner.{Guid.NewGuid():N}@techwise.test");
        var assetId = await fixture.RegisterAssetAsync(owner);
        var (intruder, _) = await fixture.RegisterAsync($"usageintruder.{Guid.NewGuid():N}@techwise.test");

        var response = await SendAsync(
            HttpMethod.Post,
            $"/api/v1/ownership/assets/{assetId}/usage",
            intruder,
            new
            {
                metricCode = "DailyUse",
                value = 1m,
                unitCode = "hours",
                notes = "Not my asset"
            });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Cart_quantity_update_is_backend_authoritative_and_respects_bounds()
    {
        var (token, productId) = await BuyerWithCartItemAsync();

        var increase = await SendAsync(
            HttpMethod.Put,
            $"/api/v1/commerce/cart/items/{productId}",
            token,
            new { quantity = 3 });
        Assert.Equal(HttpStatusCode.OK, increase.StatusCode);

        var cart = await ReadAsync(increase);
        var item = cart.GetProperty("items")[0];
        Assert.Equal(3, item.GetProperty("quantity").GetInt32());
        Assert.Equal(
            item.GetProperty("unitPrice").GetDecimal() * 3,
            cart.GetProperty("totalAmount").GetDecimal());

        // The cart carries catalogue-owned presentation data for the card, not a client invention.
        Assert.Equal(productId, item.GetProperty("productId").GetString());
        Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("brandName").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("categoryName").GetString()));
        Assert.True(item.TryGetProperty("imageUrl", out _));

        var tooLow = await SendAsync(
            HttpMethod.Put,
            $"/api/v1/commerce/cart/items/{productId}",
            token,
            new { quantity = 0 });
        Assert.Equal(HttpStatusCode.BadRequest, tooLow.StatusCode);

        var tooHigh = await SendAsync(
            HttpMethod.Put,
            $"/api/v1/commerce/cart/items/{productId}",
            token,
            new { quantity = 21 });
        Assert.Equal(HttpStatusCode.BadRequest, tooHigh.StatusCode);
    }

    [Fact]
    public async Task Mock_provider_ignores_simulated_outcome_when_override_is_disabled()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Payment:Mock:AllowOutcomeOverride"] = "false"
            })
            .Build();
        var provider = new MockPaymentProvider(configuration);

        var result = await provider.InitiateAsync(new PaymentInitiation(
            Guid.NewGuid(),
            100m,
            "EGP",
            "test-key",
            PaymentMethodCodes.Online,
            SimulatedPaymentOutcomeCodes.Failed));

        Assert.Equal(PaymentStatusCodes.Succeeded, result.StatusCode);
    }
}
