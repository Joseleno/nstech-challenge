FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

# Restore from the project files alone, so this layer is reused until a dependency changes.
# .editorconfig is part of the build: it sets analyzer severities that TreatWarningsAsErrors enforces.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/OrderService.Domain/OrderService.Domain.csproj src/OrderService.Domain/
COPY src/OrderService.Application/OrderService.Application.csproj src/OrderService.Application/
COPY src/OrderService.Infrastructure/OrderService.Infrastructure.csproj src/OrderService.Infrastructure/
COPY src/OrderService.Api/OrderService.Api.csproj src/OrderService.Api/
RUN dotnet restore src/OrderService.Api/OrderService.Api.csproj

COPY src/ src/
RUN dotnet publish src/OrderService.Api/OrderService.Api.csproj --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app .

# The non-root user that .NET images ship with; port 8080 is the image default and needs no privilege.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "OrderService.Api.dll"]
