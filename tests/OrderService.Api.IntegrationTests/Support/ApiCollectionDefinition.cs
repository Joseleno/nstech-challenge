namespace OrderService.Api.IntegrationTests.Support;

[CollectionDefinition(Name)]
public sealed class ApiCollectionDefinition : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api";
}
