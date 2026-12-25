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
        _recovery.CloseForSystemShutdown( );
        DrainProfileWritesForShutdown( );
        Dispose( );
    }

    private void DrainProfileWritesForShutdown( )
    {
        if ( !_settingsSaves.DrainForShutdown( TimeSpan.FromSeconds( SettingsShutdownTimeoutSeconds ) ) )
        {
            _session.Links.Failures.Report( PreviewFailureNames.SettingsShutdown );
        }
    }

    private const int SettingsShutdownTimeoutSeconds = 2;
}
