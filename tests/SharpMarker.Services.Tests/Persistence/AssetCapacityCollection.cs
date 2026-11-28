namespace SharpMarker.Services.Tests;

// These stress cases consume the process-wide descriptor budget and must not compete with other tests.
[CollectionDefinition( "Asset descriptor capacity", DisableParallelization = true )]
public sealed class AssetCapacityCollection;
