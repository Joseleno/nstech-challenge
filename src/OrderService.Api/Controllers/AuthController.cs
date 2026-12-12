using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrderService.Api.Contracts;
using OrderService.Api.ErrorHandling;
using OrderService.Application.Auth;

namespace OrderService.Api.Controllers;

[ApiController]
[Route("auth")]
[AllowAnonymous]
public sealed class AuthController(IssueTokenHandler handler) : ControllerBase
{
    [HttpPost("token")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<TokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public ActionResult<TokenResponse> IssueToken(TokenRequest request)
    {
        var result = handler.Handle(new IssueTokenCommand(request.Username, request.Password));

        return result.IsSuccess
            ? new TokenResponse(result.Value.Token, result.Value.ExpiresInSeconds)
            : this.ProblemFor(result.Error);
    }
}
