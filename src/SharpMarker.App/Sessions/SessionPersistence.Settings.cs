using SharpMarker.Config;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

internal sealed partial class SessionPersistence
{
    /// <summary>
    /// The session settings in force: autosave timing and what saves write. The owner replaces it when configuration reloads, so the
    /// next save, retry and deadline follow the new values.
    /// </summary>
    internal SessionConfig Settings
    {
        get;
        set
        {
            if ( field == value )
            {
                return;
            }

            field = value;
            Apply( new SaveEvent.RetryRestarted( ) );
        }
    } = new( );

    internal int RuntimeUndoLimit
    {
        get;
        set
        {
            if ( field == value )
            {
                return;
            }

            field = value;
            Apply( new SaveEvent.RetryRestarted( ) );
        }
    } = DrawingDefaultLimits.DefaultUndoLimit;

    private SessionStorePolicy Policy => SessionStorePolicy.From( Settings, RuntimeUndoLimit );

    /// <summary>
    /// Due once editing has paused for <see cref="SessionConfig.AutosaveIdleMs"/>, or work has been unsaved for
    /// <see cref="SessionConfig.AutosaveSeconds"/>, whichever comes first, and after a failed save's retry wait, which doubles with each
    /// failure. A save that would only fail again is not due until the drawing or the settings change.
    /// </summary>
    internal bool Due( bool gesture ) => NextDelay( gesture ) == TimeSpan.Zero;

    internal TimeSpan? NextDelay( bool gesture )
    {
        if ( _state is not SaveState.Dirty dirty || Settings.AutosaveSeconds <= 0 || gesture )
        {
            return null;
        }

        if ( dirty.Failure is { WaitsForChange: true } || _observed is { } observed && IsUnused( observed ) )
        {
            return null;
        }

        var now = _time.GetTimestamp( );
        var failedAgo = dirty.Failure is { } failure ? _time.GetElapsedTime( failure.At, now ) : ( TimeSpan? ) null;

        return AutosaveDeadline.Next( Settings, _time.GetElapsedTime( dirty.FirstUnsavedAt, now ),
            _time.GetElapsedTime( dirty.LastEditAt, now ), failedAgo, dirty.Failure?.Count ?? 0 );
    }
}
