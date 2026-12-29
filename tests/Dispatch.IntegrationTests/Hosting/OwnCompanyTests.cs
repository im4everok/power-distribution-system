namespace Dispatch.IntegrationTests.Hosting;

/// <summary>The test classes that share one <see cref="AppWithOwnCompany"/>. They run one after the other.</summary>
[CollectionDefinition]
public sealed class OwnCompanyTests : ICollectionFixture<AppWithOwnCompany>;
