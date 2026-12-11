using System.Collections;
using System.ComponentModel.DataAnnotations;

namespace OrderService.Api.Contracts;

// The JSON reader accepts a null inside a list, and model validation skips it.
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
internal sealed class NoNullElementsAttribute() : ValidationAttribute("The {0} field cannot contain null elements.")
{
    public override bool IsValid(object? value) => value is not IEnumerable elements || elements.Cast<object?>().All(element => element is not null);
}
