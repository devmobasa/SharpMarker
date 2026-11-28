namespace SharpMarker.Platform.Wayland;

/// <summary>Only a dialog remap needs a recovery deadline; initial mapping still waits for its compositor configure.</summary>
internal abstract record RemapConfigure
{
    private RemapConfigure( ) { }

    internal sealed record Idle : RemapConfigure;

    internal sealed record Waiting( long Deadline ) : RemapConfigure;

    internal static RemapConfigure After( RemapConfigure state, RemapConfigureEvent change ) => (state, change) switch
    {
        (_, RemapConfigureEvent.Remapped remap ) => new Waiting( remap.Deadline ),
        (_, RemapConfigureEvent.Ended ) => new Idle( ),
        _ => state
    };
}

internal abstract record RemapConfigureEvent
{
    private RemapConfigureEvent( ) { }

    internal sealed record Remapped( long Deadline ) : RemapConfigureEvent;

    /// <summary>A real configure arrived, another dialog unmapped it, or the surface closed or was disposed.</summary>
    internal sealed record Ended : RemapConfigureEvent;
}
