using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Shortcuts;
using SharpMarker.Services.Tray;
using SharpMarker.Services.Updates;

namespace SharpMarker.App;

internal sealed record TrayRequested( TrayAction Action ) : OwnerResult;

internal sealed record RecentScreenshotsChanged( ImmutableArray<RecentCapture> Captures ) : OwnerResult;

internal sealed record RecentScreenshotChecked( string Path, ulong Receipt, bool Found ) : OwnerResult;

/// <summary>A global shortcut's edge, on the owner thread.</summary>
internal sealed record ShortcutReceived( ShortcutEdge Edge, long? Timestamp = null ) : OwnerResult;

/// <summary>A global shortcuts generation ended: its source can no longer deliver a held key's release.</summary>
internal sealed record ShortcutsLost( long Generation ) : OwnerResult;

/// <summary>logind reports the session locked.</summary>
internal sealed record SessionLocked : OwnerResult;

internal sealed record ActivationRequested( ControlRequest Request, bool Rejected = false, ActivationDispatch? DispatchDecision = null ) : OwnerResult
{
    public override void Dispose( ) => DispatchDecision?.Cancel( );
}

internal sealed class ActivationDispatch( ControlDispatchDeadline deadline )
{
    private readonly TaskCompletionSource<bool> _decision = new( TaskCreationOptions.RunContinuationsAsynchronously );

    private readonly Lock _gate = new( );

    internal Task<bool> Task => _decision.Task;

    internal bool TryDecide( bool dispatch )
    {
        lock ( _gate )
        {
            // Read the clock inside the decision lock because the cancellation callback can run late.
            if ( deadline.Token.IsCancellationRequested || deadline.HasElapsed )
            {
                _decision.TrySetCanceled( deadline.Token );

                return false;
            }

            return _decision.TrySetResult( dispatch );
        }
    }

    internal void Cancel( )
    {
        lock ( _gate )
        {
            _decision.TrySetCanceled( deadline.Token );
        }
    }
}

internal sealed record CommandHistoryAsked( CommandHistoryRequest Request ) : OwnerResult;

internal sealed record UpdateChecked( UpdateResult Result, bool Manual ) : OwnerResult;

/// <summary>Copy debug info finished: whether the report reached the clipboard.</summary>
internal sealed record DebugInfoCopied( bool Copied, WorkerNotice? Feedback = null ) : OwnerResult;

internal sealed record BackgroundSetupFinished( string? Path, string? Failure, ConfiguratorFieldTarget? Field = null ) : OwnerResult;

/// <summary>
/// A desktop notification's helper ended. <paramref name="Problem"/> says for the log why it showed nothing, and <paramref name="Unseen"/> is
/// the message that the next showing tells instead.
/// </summary>
internal sealed record DesktopNotificationFinished( WorkerNotice? Failure, string? Problem = null, string? Unseen = null ) : OwnerResult;
