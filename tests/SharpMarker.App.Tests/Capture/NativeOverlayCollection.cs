namespace SharpMarker.App.Tests;

// Match the platform suite: each in-process native display belongs to one owner at a time.
[CollectionDefinition( "Native overlay", DisableParallelization = true )]
public sealed class NativeOverlayCollection
{
}
