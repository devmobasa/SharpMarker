namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewPanel
{
    private bool _busy;

    private TaskCompletionSource? _idle;

    private Task? _quitRequest;

    // A native shutdown can arrive during startup or a dialog. Keep one request until the owner thread is idle.
    internal Task RequestQuitAsync( )
    {
        if ( _quitRequest is not { IsCompleted: false } )
        {
            _quitRequest = RunWhenIdleAsync( ( ) => RunFileActionAsync( QuitCoreAsync, quitting: true ) );
        }

        return _quitRequest;
    }

    // AppKit cannot await Quit during logout/restart. Finish text, checkpoint recovery and drain prepared profile writes before exit.
    internal void CloseForSystemShutdown( )
    {
        if ( _quitting )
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
            Console.Error.WriteLine( "Settings shutdown deadline expired; pending profile changes may not have been saved." );
        }
    }

    private async Task RunWhenIdleAsync( Func<Task> action )
    {
        while ( _busy && !_quitting )
        {
            await _idle!.Task;
        }

        if ( !_quitting )
        {
            await action( );
        }
    }

    private void BeginBusy( )
    {
        _busy = true;
        _idle = new( TaskCreationOptions.RunContinuationsAsynchronously );
    }

    private void EndBusy( )
    {
        _busy = false;
        var idle = _idle;
        _idle = null;
        idle?.TrySetResult( );
        _autosave.Observe( );
    }

    private const int SettingsShutdownTimeoutSeconds = 2;
}
