using Microsoft.AspNetCore.Mvc;
using TechWise.Api.ErrorHandling;
using TechWise.Api.Security;
using TechWise.Application.Abstractions.Identity;
using TechWise.Application.Commerce;

namespace TechWise.Api.Controllers;

[ApiController]
[Route("api/v1/commerce")]
[Produces("application/json")]
[RequireAccess]
public sealed class CommerceController(ICommerceService commerce, ICurrentUserAccessor currentUser) : ControllerBase
{
    [HttpGet("cart")]
    public async Task<ActionResult<CommerceCart>> GetCart(CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();
        return userId is null ? UnauthorizedProblem() : Ok(await commerce.GetCartAsync(userId.Value, cancellationToken));
    }

    [HttpPost("cart/items")]
    [ProducesResponseType<CommerceCart>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CommerceCart>> AddItem([FromBody] AddCartItemRequest request, CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();
        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        try
        {
            return Ok(await commerce.AddItemAsync(userId.Value, request, cancellationToken));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiProblemFactory.Create(HttpContext, StatusCodes.Status400BadRequest, detail: exception.Message, code: "invalid_cart_request"));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(ApiProblemFactory.Create(HttpContext, StatusCodes.Status404NotFound, detail: exception.Message, code: "product_not_found"));
        }
    }

    [HttpPut("cart/items/{productId:guid}")]
    [ProducesResponseType<CommerceCart>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CommerceCart>> UpdateItem(
        Guid productId,
        [FromBody] UpdateCartItemRequest request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();
        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        try
        {
            return Ok(await commerce.UpdateItemAsync(userId.Value, productId, request, cancellationToken));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiProblemFactory.Create(HttpContext, StatusCodes.Status400BadRequest, detail: exception.Message, code: "invalid_cart_request"));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(ApiProblemFactory.Create(HttpContext, StatusCodes.Status404NotFound, detail: exception.Message, code: "cart_item_not_found"));
        }
    }

    [HttpDelete("cart/items/{productId:guid}")]
    public async Task<ActionResult<CommerceCart>> RemoveItem(Guid productId, CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();
        return userId is null
            ? UnauthorizedProblem()
            : Ok(await commerce.RemoveItemAsync(userId.Value, productId, cancellationToken));
    }

    [HttpGet("orders")]
    [ProducesResponseType<IReadOnlyList<CommerceOrder>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CommerceOrder>>> GetOrders(CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();
        return userId is null
            ? UnauthorizedProblem()
            : Ok(await commerce.GetOrdersAsync(userId.Value, cancellationToken));
    }

    [HttpPost("checkout")]
    [ProducesResponseType<CheckoutResult>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CheckoutResult>> Checkout([FromBody] CheckoutRequest request, CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();
        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        try
        {
            return Ok(await commerce.CheckoutAsync(userId.Value, request, cancellationToken));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiProblemFactory.Create(HttpContext, StatusCodes.Status400BadRequest, detail: exception.Message, code: "invalid_checkout_request"));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(ApiProblemFactory.Create(HttpContext, StatusCodes.Status409Conflict, detail: exception.Message, code: "checkout_failed"));
        }
    }

    [HttpPost("listings/{listingId:guid}/checkout")]
    [ProducesResponseType<CheckoutResult>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CheckoutResult>> CheckoutListing(
        Guid listingId,
        [FromBody] CheckoutRequest request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();
        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        try
        {
            return Ok(await commerce.CheckoutListingAsync(userId.Value, listingId, request, cancellationToken));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiProblemFactory.Create(HttpContext, StatusCodes.Status400BadRequest, detail: exception.Message, code: "invalid_checkout_request"));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(ApiProblemFactory.Create(HttpContext, StatusCodes.Status409Conflict, detail: exception.Message, code: "marketplace_checkout_failed"));
        }
    }

    [HttpPost("orders/{orderId:guid}/confirm-delivery")]
    [ProducesResponseType<CheckoutResult>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CheckoutResult>> ConfirmDelivery(
        Guid orderId,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();
        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        try
        {
            return Ok(await commerce.ConfirmDeliveryAsync(userId.Value, orderId, cancellationToken));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(ApiProblemFactory.Create(HttpContext, StatusCodes.Status404NotFound, detail: exception.Message, code: "order_not_found"));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(ApiProblemFactory.Create(HttpContext, StatusCodes.Status409Conflict, detail: exception.Message, code: "invalid_order_transition"));
        }
    }

    private ObjectResult UnauthorizedProblem() =>
        Unauthorized(ApiProblemFactory.Create(
            HttpContext,
            StatusCodes.Status401Unauthorized,
            detail: "Authentication is required to use the cart and checkout."));
}
