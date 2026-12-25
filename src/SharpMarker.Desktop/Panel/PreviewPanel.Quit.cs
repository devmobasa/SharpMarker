namespace SharpMarker.Desktop;

internal sealed partial class PreviewPanel
{
    // A native shutdown can arrive during startup or a dialog. Keep one request until the owner thread is idle.
    internal Task RequestQuitAsync( ) =>
        _gate.RequestQuitAsync( ( ) => RunFileActionAsync( QuitCoreAsync, quitting: true ) );

    // AppKit cannot await Quit during logout/restart. Finish text, checkpoint recovery and drain prepared profile writes before exit.
    internal void CloseForSystemShutdown( )
    {
        if ( _gate.Quitting )
        {
            return;
        }

        _lifecycle.Dispose( );
        HideOverlay( );
        // Finish reserves up to half of the 2-second drain budget (1 s) for a recovery copy, completing before the recovery checkpoint and lease release.
        _saver.FinishForShutdown( _session.Controller.PersistenceSnapshot, TimeSpan.FromSeconds( RecoveryShutdownTiming.DrainSeconds ) );
        _recovery.CloseForSystemShutdown( );
        _profile.DrainForShutdown( );
        Dispose( );
    }
}
