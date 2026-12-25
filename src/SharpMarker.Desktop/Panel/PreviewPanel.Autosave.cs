using Avalonia.Threading;
using SharpMarker.Domain;

namespace SharpMarker.Desktop;

internal sealed partial class PreviewPanel
{
    internal bool CheckSessionAutosave( ) => _saver.Check( );

    bool IPreviewSessionSaverHost.CanAutosave =>
        !_gate.Quitting && _recovery.Start is not (RecoveryStart.NotStarted or RecoveryStart.Restoring) &&
        _session.Controller.State.Config.Session.Save &&
        !HasRecoveredNamedDrawing &&
        (!OperatingSystem.IsWindows( ) || _sessionFiles is { } files && (files.DefaultReady || files.IsOwnedNamedSession( _saver.OwnsPath )));

    bool IPreviewSessionSaverHost.AutosaveBlocked =>
        _gate.Busy || !_saver.SessionWork.IsCompleted || _session.Controller.HasGesture ||
        _session.Controller.Router.AcceptsText;

    void IPreviewSessionSaverHost.StartAutosave( Session snapshot ) =>
        TrackSessionWork( SaveSessionEffectAsync( snapshot, automatic: true ) );

    private void TrackSessionWork( Task work )
    {
        _saver.TrackFileWork( work );
        _ = RescheduleAfterSessionWorkAsync( work );
    }

    private async Task RescheduleAfterSessionWorkAsync( Task work )
    {
        await work.ConfigureAwait( ConfigureAwaitOptions.SuppressThrowing );
        Dispatcher.UIThread.Post( _saver.Observe );
    }
}
