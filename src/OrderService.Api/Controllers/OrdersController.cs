using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using OrderService.Api.Auth;
using OrderService.Api.Contracts;
using OrderService.Api.ErrorHandling;
using OrderService.Application.Orders.Commands.CancelOrder;
using OrderService.Application.Orders.Commands.ConfirmOrder;
using OrderService.Application.Orders.Commands.PlaceOrder;
using OrderService.Application.Orders.Queries.GetOrderById;
using OrderService.Application.Orders.Queries.ListOrders;
using OrderService.Domain.Common;
using OrderService.Domain.Orders;

namespace OrderService.Api.Controllers;

[ApiController]
[Route("orders")]
public sealed class OrdersController(
    PlaceOrderHandler placeOrder,
    ConfirmOrderHandler confirmOrder,
    CancelOrderHandler cancelOrder,
    GetOrderByIdHandler getOrderById,
    ListOrdersHandler listOrders) : ControllerBase
{
    private const string IdempotencyKeyHeader = "Idempotency-Key";

    [HttpPost]
    [ProducesResponseType<OrderDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<OrderDto>> Place(
        PlaceOrderRequest request,
        [FromHeader(Name = IdempotencyKeyHeader), MaxLength(64, ErrorMessage = "The Idempotency-Key header must have at most 64 characters.")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        // The binder reads an empty header as null, which would create the order without idempotency.
        if (idempotencyKey is null && Request.Headers.ContainsKey(IdempotencyKeyHeader))
        {
            ModelState.AddModelError(IdempotencyKeyHeader, "The Idempotency-Key header cannot be empty.");
            return ValidationProblem(ModelState);
        }

        var command = new PlaceOrderCommand(
            User.ToRequester(),
            request.CustomerId!.Value,
            Currency.From(request.Currency),
            [.. request.Items.Select(item => new RequestedItem(item.ProductId!.Value, item.Quantity))],
            idempotencyKey);

        var result = await placeOrder.HandleAsync(command, cancellationToken);
        if (result.IsFailure)
        {
            return this.ProblemFor(result.Error);
        }

        // A replay answers like the first request, 201 with the Location, and says so in a header.
        if (result.Value.Replayed)
        {
            Response.Headers["Idempotent-Replayed"] = "true";
        }

        return CreatedAtAction(nameof(GetById), new { id = result.Value.Order.Id }, result.Value.Order);
    }

    [HttpPost("{id:guid}/confirm")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderDto>> Confirm(Guid id, CancellationToken cancellationToken)
    {
        var result = await confirmOrder.HandleAsync(new ConfirmOrderCommand(User.ToRequester(), id), cancellationToken);

        return result.IsSuccess ? result.Value : this.ProblemFor(result.Error);
    }

    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDto>> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await cancelOrder.HandleAsync(new CancelOrderCommand(User.ToRequester(), id), cancellationToken);

        return result.IsSuccess ? result.Value : this.ProblemFor(result.Error);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await getOrderById.HandleAsync(new GetOrderByIdQuery(User.ToRequester(), id), cancellationToken);

        return result.IsSuccess ? result.Value : this.ProblemFor(result.Error);
    }

    [HttpGet]
    [ProducesResponseType<OrderPage>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<OrderPage>> List([FromQuery] ListOrdersRequest request, CancellationToken cancellationToken)
    {
        var query = new ListOrdersQuery(
            User.ToRequester(), request.CustomerId, request.Status, request.From, request.To, request.Page, request.PageSize);

        var result = await listOrders.HandleAsync(query, cancellationToken);

        return result.IsSuccess ? result.Value : this.ProblemFor(result.Error);
    }
}
