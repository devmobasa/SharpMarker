namespace SharpMarker.TestSupport;

/// <summary>Resolves an overlay's wire identity, optionally selecting the shell role assigned to a named output.</summary>
internal static class FakeSurfaceTargets
{
    internal static uint ForOverlay( IReadOnlyDictionary<uint, FakeOutput> roles, string? outputName, uint layer, uint xdg )
    {
        if ( outputName is not null )
        {
            return roles.Single( pair => pair.Value.Name == outputName ).Key;
        }

        if ( layer != 0 )
        {
            return layer;
        }

        if ( xdg != 0 )
        {
            return xdg;
        }

        throw new InvalidOperationException( "The client has no overlay surface." );
    }
}
