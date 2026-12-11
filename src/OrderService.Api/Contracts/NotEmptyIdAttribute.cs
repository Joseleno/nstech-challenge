using System.ComponentModel.DataAnnotations;

namespace OrderService.Api.Contracts;

// [Required] accepts Guid.Empty, which is never a valid Id here.
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
internal sealed class NotEmptyIdAttribute() : ValidationAttribute("The {0} field cannot be an empty Id.")
{
    public override bool IsValid(object? value) => value is not Guid id || id != Guid.Empty;
}
