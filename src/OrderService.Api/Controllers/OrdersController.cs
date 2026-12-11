using Microsoft.AspNetCore.Mvc;
using OrderService.Api.Auth;
using OrderService.Api.Contracts;
using OrderService.Api.ErrorHandling;
using OrderService.Application.Orders.Commands.PlaceOrder;
using OrderService.Application.Orders.Queries.GetOrderById;
using OrderService.Domain.Common;
using OrderService.Domain.Orders;

namespace OrderService.Api.Controllers;

[ApiController]
[Route("orders")]
public sealed class OrdersController(PlaceOrderHandler placeOrder, GetOrderByIdHandler getOrderById) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<OrderDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<OrderDto>> Place(PlaceOrderRequest request, CancellationToken cancellationToken)
    {
        var command = new PlaceOrderCommand(
            User.ToRequester(),
            request.CustomerId!.Value,
            Currency.From(request.Currency),
            [.. request.Items.Select(item => new RequestedItem(item.ProductId!.Value, item.Quantity))]);

        var result = await placeOrder.HandleAsync(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value.Id }, result.Value)
            : this.ProblemFor(result.Error);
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
}
