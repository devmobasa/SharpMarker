using SharpMarker.Config;
using SharpMarker.Foundation;
using SharpMarker.Services.Integration;

namespace SharpMarker.App;

internal sealed partial class DesktopIntegration
{
    private readonly CancellationTokenSource _backgroundStop = new( );

    private Task _backgroundWork = Task.CompletedTask;

    private bool _backgroundStopped;

    /// <summary>The prepared user-unit installer; replaceable so App tests never contact systemd or a desktop.</summary>
    internal Func<CancellationToken, Task<SetupResult>>? BackgroundSetup { get; set; }

    private void SetupBackground( )
    {
        if ( _daemonMode || !_backgroundWork.IsCompleted )
        {
            return;
        }

        if ( !_host.Config.Daemon.Enabled )
        {
            CompleteBackgroundSetup( new( null, _controller.UiText.Tour.BackgroundDaemonDisabled, ConfiguratorFieldTarget.DaemonEnabled ) );

            return;
        }

        var setup = BackgroundSetup;
        if ( setup is null )
        {
            var bundle = Path.GetFullPath( Path.Combine( _companionDirectory, LocalNames.ParentDirectory ) );
            var integration = new IntegrationSetup( _paths, bundle );
            setup = integration.EnableAtLoginAsync;
        }

        _backgroundWork = RunBackgroundSetup( setup, _backgroundStop.Token );
    }

    private Task RunBackgroundSetup( Func<CancellationToken, Task<SetupResult>> setup, CancellationToken stop ) => Task.Run( async ( ) =>
    {
        BackgroundSetupFinished result;
        try
        {
            var installed = await setup( stop )
                .ConfigureAwait( false );
            result = new( installed.Path, null );
        }
        catch ( Exception error ) when ( !FailurePolicy.IsOutOfMemory( error ) )
        {
            result = new( null, error.Message );
        }

        _completions.Post( result );
    } );

    private void CompleteBackgroundSetup( BackgroundSetupFinished result ) =>
        _host.Run( _controller.BackgroundModeFinished( result.Path, result.Failure, result.Field ) );

    private void StopBackgroundSetup( )
    {
        if ( _backgroundStopped )
        {
            return;
        }

        _backgroundStopped = true;
        _backgroundStop.Cancel( );
        ShutdownWait.For( _backgroundWork, TimeSpan.FromSeconds( LocalNames.ShutdownSeconds ) );
        _backgroundStop.Dispose( );
    }
}

file static class LocalNames
{
    internal const string ParentDirectory = "..";

    internal const int ShutdownSeconds = 5;
}
