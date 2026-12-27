using Xunit;

namespace Orchideskit.Tests.Harness;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class IsolatedCollectionDefinition
{
    public const string Name = "IsolatedDataDir";

    private IsolatedCollectionDefinition() { }
}
