namespace EntraSample.Events.Web.UiTests.Infrastructure;

/// <summary>
/// One collection for the whole suite: a single API + Web + browser serves every test class,
/// and xUnit runs the classes sequentially — necessary because the edge cases stop the shared
/// API process.
/// </summary>
[CollectionDefinition(Name)]
public sealed class SampleAppsCollection : ICollectionFixture<SampleAppsFixture>
{
    /// <summary>The collection name test classes attach to.</summary>
    public const string Name = "sample apps";
}
