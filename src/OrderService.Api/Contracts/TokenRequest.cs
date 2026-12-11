using System.ComponentModel.DataAnnotations;

namespace OrderService.Api.Contracts;

public sealed record TokenRequest([Required] string Username, [Required] string Password);
