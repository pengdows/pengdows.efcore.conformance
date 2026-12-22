using Xunit;

namespace pengdows.efcore.conformance.EF10.Services;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ServiceTestCollection
{
    public const string Name = "EF10 service-level tests";
}
