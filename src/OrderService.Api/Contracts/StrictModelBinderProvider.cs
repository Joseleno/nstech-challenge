using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace OrderService.Api.Contracts;

// The default binders accept more than the API documents. For an enum, "Placed,Confirmed" or "1": Enum.Parse reads a
// list as a bitwise OR, so that status filter became Canceled. For a DateTimeOffset, a date without an offset, read in
// the server's time zone: the same query gave other pages in the container (UTC) than on a machine at UTC-3.
internal sealed partial class StrictModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var type = context.Metadata.UnderlyingOrModelType;
        if (type.IsEnum)
        {
            return new EnumNameBinder(type);
        }

        return type == typeof(DateTimeOffset) ? new DateTimeOffsetWithOffsetBinder() : null;
    }

    // Null when nothing was sent, so the property keeps its default.
    private static string? ReadValue(ModelBindingContext bindingContext)
    {
        var result = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
        if (result == ValueProviderResult.None)
        {
            return null;
        }

        bindingContext.ModelState.SetModelValue(bindingContext.ModelName, result);
        return string.IsNullOrEmpty(result.FirstValue) ? null : result.FirstValue;
    }

    private static void Reject(ModelBindingContext bindingContext, string value, string expected) =>
        bindingContext.ModelState.TryAddModelError(
            bindingContext.ModelName,
            $"The value '{value}' is not valid for {bindingContext.ModelMetadata.GetDisplayName()}: {expected}.");

    private sealed class EnumNameBinder(Type enumType) : IModelBinder
    {
        public Task BindModelAsync(ModelBindingContext bindingContext)
        {
            if (ReadValue(bindingContext) is not { } value)
            {
                return Task.CompletedTask;
            }

            var names = Enum.GetNames(enumType);
            var name = Array.Find(names, candidate => candidate.Equals(value, StringComparison.OrdinalIgnoreCase));
            if (name is null)
            {
                Reject(bindingContext, value, $"use one of {string.Join(", ", names)}");
            }
            else
            {
                bindingContext.Result = ModelBindingResult.Success(Enum.Parse(enumType, name));
            }

            return Task.CompletedTask;
        }
    }

    private sealed partial class DateTimeOffsetWithOffsetBinder : IModelBinder
    {
        public Task BindModelAsync(ModelBindingContext bindingContext)
        {
            if (ReadValue(bindingContext) is not { } value)
            {
                return Task.CompletedTask;
            }

            if (IsoDateTimeWithOffset().IsMatch(value)
                && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                bindingContext.Result = ModelBindingResult.Success(date);
            }
            else
            {
                Reject(bindingContext, value, "use an ISO 8601 date and time with Z or an offset, such as 2026-12-01T00:00:00-03:00");
            }

            return Task.CompletedTask;
        }

        [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}T.+(Z|[+-]\d{2}:\d{2})$")]
        private static partial Regex IsoDateTimeWithOffset();
    }
}
