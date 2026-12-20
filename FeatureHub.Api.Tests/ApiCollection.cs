namespace FeatureHub.Api.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "FeatureHub API";
}
