using SharpMarker.Foundation;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Configurator.Model;

/// <summary>
/// Hyprland's binds for the Keybindings page. The window keeps one source, so a rebuilt page shows the last reading without asking again;
/// <see cref="Refresh"/> asks again. Readings arrive on the thread that asked, the UI thread, one at a time, and only the newest one counts.
/// </summary>
internal sealed class HyprlandKeySource
{
    private readonly Func<CancellationToken, Task<HyprlandBindsReading>> _read;

    private readonly LatestRead<HyprlandBindsReading> _reading;

    /// <param name="read">Reads the binds; a stand-in in tests, <see cref="HyprlandBinds.ReadAsync"/> in the application.</param>
    internal HyprlandKeySource( Func<CancellationToken, Task<HyprlandBindsReading>> read )
    {
        _read = read;
        _reading = new LatestRead<HyprlandBindsReading>( ReadAsync, Show );
        Refresh( );
    }

    /// <summary>The newest reading; outside Hyprland, and until the first reading arrives, it says Hyprland is not running.</summary>
    internal HyprlandBindsReading Reading { get; private set; } = HyprlandBindsReading.NotHyprland;

    /// <summary>The chords the newest reading's binds take first.</summary>
    internal HyprlandKeyMap Map { get; private set; } = HyprlandKeyMap.Empty;

    /// <summary>True when this runs inside Hyprland, whether or not its binds could be read.</summary>
    internal bool IsHyprland => Reading.Status != HyprlandBindsStatus.NotHyprland;

    /// <summary>Raised on the UI thread after a new reading replaced the previous one.</summary>
    internal event Action? Changed;

    /// <summary>The source of the running application: Hyprland's request socket, or nothing on other desktops.</summary>
    internal static HyprlandKeySource Live( ) => new( HyprlandBinds.ReadAsync );

    /// <summary>Reads the binds again; the reading in flight is cancelled, and one that a newer one overtakes is dropped.</summary>
    internal void Refresh( ) => _reading.Request( );

    /// <summary>One reading; one that fails says the binds could not be read, with why.</summary>
    private async Task<HyprlandBindsReading> ReadAsync( CancellationToken stop )
    {
        try
        {
            return await _read( stop );
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) && !stop.IsCancellationRequested )
        {
            return HyprlandBindsReading.Unavailable( error.Message );
        }
    }

    private void Show( HyprlandBindsReading reading )
    {
        Reading = reading;
        Map = HyprlandKeyMap.From( reading.Binds );
        Changed?.Invoke( );
    }
}
