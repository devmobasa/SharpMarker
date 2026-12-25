using Avalonia.Threading;
using SharpMarker.Domain;

namespace SharpMarker.Desktop;

internal sealed partial class PreviewPanel
{
    private readonly PreviewAutosave _autosave;

    internal bool CheckSessionAutosave( ) => _autosave.Check( );

    private bool CanAutosave( ) => !_gate.Quitting && _recovery.Start != RecoveryStart.NotStarted &&
                                 !HasRecoveredNamedDrawing && (!OperatingSystem.IsWindows( ) ||
                                  _sessionFiles is { } files && (files.DefaultReady || files.OwnsNamedSession));

    private bool AutosaveBlocked( ) => _gate.Busy || !_saver.SessionWork.IsCompleted || _session.Controller.HasGesture ||
                                      _session.Controller.Router.AcceptsText;

    private void StartAutosave( Session snapshot ) => TrackSessionWork( SaveSessionEffectAsync( snapshot, automatic: true ) );

    private void TrackSessionWork( Task work )
    {
        _saver.TrackFileWork( work );
        _ = RescheduleAfterSessionWorkAsync( work );
    }

    private async Task RescheduleAfterSessionWorkAsync( Task work )
    {
        await work.ConfigureAwait( ConfigureAwaitOptions.SuppressThrowing );
        Dispatcher.UIThread.Post( _autosave.Observe );
    }
}
