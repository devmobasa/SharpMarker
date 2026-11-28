using SharpMarker.Config;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Services.Diagnostics;

/// <summary>The overlay shortcuts Hyprland takes first, from its binds and the effective configuration, as Settings › Keybindings finds them.</summary>
internal static class HyprlandKeysProbe
{
    internal static async Task<DoctorHyprlandKeys> ReadAsync( AppConfig config, CancellationToken stop )
    {
        var reading = await HyprlandBinds
            .ReadAsync( stop )
            .ConfigureAwait( false );

        return From( reading, config );
    }

    internal static DoctorHyprlandKeys From( HyprlandBindsReading reading, AppConfig config ) => reading.Status switch
    {
        HyprlandBindsStatus.NotHyprland => new( DoctorHyprlandState.NotHyprland, null, [] ),
        HyprlandBindsStatus.Unavailable => new( DoctorHyprlandState.Unavailable, reading.Problem, [] ),
        _ => new( DoctorHyprlandState.Read, null, [.. HyprlandKeyConflicts.Find( reading.Binds, config ).Select( Taken )] )
    };

    private static DoctorTakenKey Taken( HyprlandTakenKey key ) => new( key.Command.Value, key.Label, key.Bind.Action, key.Yours );
}
