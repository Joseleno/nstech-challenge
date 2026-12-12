using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc.ModelBinding.Binders;
using OrderService.Api.Auth;
using OrderService.Api.Contracts;
using OrderService.Api.ErrorHandling;
using OrderService.Api.OpenApi;
using OrderService.Application.Auth;
using OrderService.Application.Orders.Commands.CancelOrder;
using OrderService.Application.Orders.Commands.ConfirmOrder;
using OrderService.Application.Orders.Commands.PlaceOrder;
using OrderService.Application.Orders.Queries.GetOrderById;
using OrderService.Application.Orders.Queries.ListOrders;
using OrderService.Application.Products.Queries.ListProducts;
using OrderService.Infrastructure;
using Serilog;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSerilog((services, logger) => logger
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .WriteTo.Console(new RenderedCompactJsonFormatter()));

// The default traceId is the full W3C traceparent; the bare trace id is the value the logs carry,
// so a client can quote it and it is found as is.
builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = context =>
        context.ProblemDetails.Extensions["traceId"] =
            Activity.Current?.TraceId.ToHexString() ?? context.HttpContext.TraceIdentifier);
builder.Services.AddExceptionHandler<UnhandledExceptionHandler>();

builder.Services.AddControllers(options =>
    {
        // Every field that is required says so with [Required]. The implicit rule only added "The request field
        // is required" next to the real error when the body had a value of the wrong type.
        options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;

        // Ahead of the default enum binder, and still behind the body and header binders.
        var enumBinder = options.ModelBinderProviders.OfType<EnumTypeModelBinderProvider>().Single();
        options.ModelBinderProviders.Insert(options.ModelBinderProviders.IndexOf(enumBinder), new StrictModelBinderProvider());
    })
    .AddJsonOptions(options =>
    {
        ConfigureJson(options.JsonSerializerOptions);

        // The parser's message names the request type and the byte position; the client gets a fixed text for the field.
        options.AllowInputFormatterExceptionMessages = false;
    });

// The OpenAPI document is built from the minimal API JSON options, not the MVC ones above: the same settings
// make it describe the status as text and the numbers as numbers only, as the API reads them.
builder.Services.ConfigureHttpJsonOptions(options => ConfigureJson(options.SerializerOptions));
builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IssueTokenHandler>();
builder.Services.AddScoped<PlaceOrderHandler>();
builder.Services.AddScoped<ConfirmOrderHandler>();
builder.Services.AddScoped<CancelOrderHandler>();
builder.Services.AddScoped<GetOrderByIdHandler>();
builder.Services.AddScoped<ListOrdersHandler>();
builder.Services.AddScoped<ListProductsHandler>();

builder.Services.AddInfrastructure(builder.Configuration);

// Off unless configured: Development and the compose file turn it on.
var openApiEnabled = builder.Configuration.GetValue<bool>("OpenApi:Enabled");
if (openApiEnabled)
{
    builder.Services.AddOrderServiceOpenApi();
}

var app = builder.Build();

app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (openApiEnabled)
{
    // Before authorization: the token is required by default, also for paths that are not endpoints, and the UI's
    // own files have to load before anyone can paste a token in it.
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Order Service v1"));
}

// Called explicitly so they run after the middleware above: otherwise WebApplication adds them
// right after routing, and a 401 or 403 would leave without ProblemDetails and without a request log.
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready").AllowAnonymous();

if (openApiEnabled)
{
    app.MapOpenApi().AllowAnonymous();
}

await app.RunAsync();

static void ConfigureJson(JsonSerializerOptions options)
{
    options.Converters.Add(new JsonStringEnumConverter());

    // The web defaults also read a number written as a string, so "quantity": "2" would pass as 2.
    options.NumberHandling = JsonNumberHandling.Strict;
}
