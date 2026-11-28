using Avalonia.Threading;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview;

/// <summary>Tracks edits and arms a one-shot owner timer for the next automatic save, trying again shortly while one is held back.</summary>
internal sealed class PreviewAutosave( PreviewSession session, Func<bool> permitted, Func<bool> blocked, Action<Session> save )
{
    private static readonly TimeSpan MinimumDelay = TimeSpan.FromMilliseconds( 1 );

    /// <summary>How soon a due save that a gesture, typing, a busy panel or other session work held back is tried again.</summary>
    private static readonly TimeSpan BlockedRetry = TimeSpan.FromSeconds( 1 );

    private IDisposable? _timer;

    private long? _dirtyAt;

    private long _editedAt;

    private long? _failedAt;

    private Session? _saved;

    private Session? _observed;

    internal void Observe( )
    {
        if ( NextDelay( ) is not { } delay )
        {
            Stop( );

            return;
        }

        // An edit during a drag keeps the armed timer, which comes back for a held save, rather than making one per motion.
        if ( _timer is null || !blocked( ) )
        {
            Stop( );
            Arm( delay );
        }
    }

    internal void Resume( )
    {
        if ( _timer is null && _dirtyAt is not null && !blocked( ) )
        {
            Observe( );
        }
    }

    internal bool Check( )
    {
        Stop( );
        if ( NextDelay( ) is not { } delay )
        {
            return false;
        }

        if ( delay > TimeSpan.Zero || blocked( ) )
        {
            // Nothing else is sure to come back for a due save that was held back, such as a press that ends without an edit.
            Arm( delay > TimeSpan.Zero ? delay : BlockedRetry );

            return true;
        }

        _editedAt = session.Now;
        _dirtyAt = _editedAt;
        save( session.Controller.PersistenceSnapshot );

        return true;
    }

    internal void Saved( Session snapshot )
    {
        _saved = snapshot;
        _dirtyAt = null;
        _failedAt = null;
        Stop( );
    }

    internal void Failed( ) => _failedAt = session.Now;

    internal void Stop( )
    {
        _timer?.Dispose( );
        _timer = null;
    }

    private void Arm( TimeSpan delay ) => _timer = DispatcherTimer.RunOnce( ( ) => Check( ), delay > MinimumDelay ? delay : MinimumDelay );

    private TimeSpan? NextDelay( )
    {
        var snapshot = session.Snapshot;
        if ( !session.HasChanges || PreviewRecovery.IsSameDrawing( _saved, snapshot ) )
        {
            _dirtyAt = null;

            return null;
        }

        var now = session.Now;
        if ( !PreviewRecovery.IsSameDrawing( _observed, snapshot ) )
        {
            _observed = snapshot;
            _editedAt = now;
        }

        _dirtyAt ??= _editedAt;
        var config = session.Controller.State.Config.Session;
        if ( !permitted( ) || !config.Save || config.AutosaveSeconds <= 0 )
        {
            return null;
        }

        var failedAgo = _failedAt is { } failed ? session.Elapsed( failed, now ) : ( TimeSpan? ) null;

        return AutosaveDeadline.Next( config, session.Elapsed( _dirtyAt.Value, now ), session.Elapsed( _editedAt, now ), failedAgo );
    }
}
