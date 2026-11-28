using Avalonia.Threading;
using SharpMarker.Domain;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewPanel
{
    private readonly PreviewAutosave _autosave;

    internal bool CheckSessionAutosave( ) => _autosave.Check( );

    private bool CanAutosave( ) => !_quitting && _recovery.Start != RecoveryStart.NotStarted &&
                                 (!OperatingSystem.IsWindows( ) || !HasRecoveredNamedDrawing &&
                                  _sessionFiles is { } files && (files.DefaultReady || files.OwnsNamedSession));

    private bool AutosaveBlocked( ) => _busy || !_sessionWork.IsCompleted || _session.Controller.HasGesture ||
                                      _session.Controller.Router.AcceptsText;

    private void StartAutosave( Session snapshot ) => TrackSessionWork( SaveSessionEffectAsync( snapshot, automatic: true ) );

    private void TrackSessionWork( Task work )
    {
        _sessionWork = work;
        _ = RescheduleAfterSessionWorkAsync( work );
    }

    private async Task RescheduleAfterSessionWorkAsync( Task work )
    {
        await work.ConfigureAwait( ConfigureAwaitOptions.SuppressThrowing );
        Dispatcher.UIThread.Post( _autosave.Observe );
    }
}
