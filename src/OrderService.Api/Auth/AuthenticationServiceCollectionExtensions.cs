using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OrderService.Application.Abstractions;

namespace OrderService.Api.Auth;

internal static class AuthenticationServiceCollectionExtensions
{
    private static readonly TimeSpan ClockSkew = TimeSpan.FromSeconds(30);

    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(
                jwt => !string.IsNullOrWhiteSpace(jwt.Issuer) && !string.IsNullOrWhiteSpace(jwt.Audience),
                "Jwt:Issuer and Jwt:Audience are required.")
            .Validate(
                jwt => !string.IsNullOrWhiteSpace(jwt.SigningKey)
                    && Encoding.UTF8.GetByteCount(jwt.SigningKey) >= JwtOptions.MinimumSigningKeyBytes,
                $"Jwt:SigningKey must have at least {JwtOptions.MinimumSigningKeyBytes} bytes and not be blank.")
            .ValidateOnStart();
        services.AddHostedService<DemonstrationKeyWarning>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, options) =>
            {
                var jwt = options.Value;

                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = jwt.CreateSigningKey(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = TokenClaims.Subject,
                    RoleClaimType = TokenClaims.Role,

                    // The API validates only the tokens it issues: 30 seconds covers clock drift between
                    // instances, where the 5-minute default would keep an expired token valid for longer.
                    ClockSkew = ClockSkew,
                };

                // A signed token still needs the two claims the controllers read, one Guid subject and one known
                // role: without them it gets 401, instead of a 500 for a subject that is not a Guid, or the admin
                // role found inside an array of roles.
                bearer.Events = new JwtBearerEvents
                {
                    OnTokenValidated = context =>
                    {
                        if (context.Principal is null || !TokenClaims.HaveOneGuidSubjectAndOneKnownRole(context.Principal))
                        {
                            context.Fail("The token must carry one Guid subject and one known role.");
                        }

                        return Task.CompletedTask;
                    },
                };
            });

        // Secure by default: a route without [AllowAnonymous] requires a valid token.
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        var demoUsers = configuration.GetSection(DemoUser.SectionName).Get<DemoUser[]>() ?? [];
        services.AddSingleton<IUserDirectory>(new ConfigurationUserDirectory(demoUsers));
        services.AddSingleton<ITokenIssuer, JwtTokenIssuer>();

        return services;
    }
}
