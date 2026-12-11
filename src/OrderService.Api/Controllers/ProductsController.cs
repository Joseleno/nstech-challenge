using Microsoft.AspNetCore.Mvc;
using OrderService.Application.Products.Queries.ListProducts;

namespace OrderService.Api.Controllers;

[ApiController]
[Route("products")]
public sealed class ProductsController(ListProductsHandler listProducts) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ProductDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<ProductDto>>> List(CancellationToken cancellationToken) =>
        Ok(await listProducts.HandleAsync(cancellationToken));
}
