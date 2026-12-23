using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using SharpMarker.AvaloniaHost;
using SharpMarker.Config;
using SharpMarker.Foundation;

namespace SharpMarker.Configurator;

/// <summary>
/// Runs one companion application, the file picker, Settings or About, with the lifetime plumbing they share: the caller chooses the
/// application and how it shuts down, the host watches standard input for its owner's end when asked, and every companion reports to its
/// owner through <see cref="Emit"/>.
/// </summary>
internal static class CompanionHost
{
    internal static int Start( Func<PickerOwner, Application> create, ShutdownMode shutdown, bool watchOwner, bool monitorMessages = false )
    {
        using var input = Console.OpenStandardInput( );
        using var stopped = new CancellationTokenSource( );
        var owner = new PickerOwner( );
        try
        {
            if ( OperatingSystem.IsMacOS( ) )
            {
                AvaloniaLocator.Current = new ManagedRenderServices( AvaloniaLocator.Current );
            }

            var app = AppBuilder.Configure<Application>( ( ) => create( owner ) );
            // Input can already be waiting: its callbacks must not create Avalonia's dispatcher on a pool thread before UI setup.
            app.AfterSetup( builder =>
            {
                if ( watchOwner )
                {
                    _ = WatchAsync( input, owner, monitorMessages, stopped.Token );
                }
            } );

            return app
                .UsePlatformDetect( )
                .With( new X11PlatformOptions { UseDBusFilePicker = false } )
                .StartWithClassicDesktopLifetime( [], shutdown );
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            Emit( new PngPickerMessage.Failed( error.Message ) );

            return 1;
        }
        finally
        {
            stopped.Cancel( );
        }
    }

    internal static async Task WatchAsync( Stream input, PickerOwner owner, bool monitorMessages, CancellationToken stop )
    {
        try
        {
            if ( monitorMessages )
            {
                await MonitorDiscoveryProtocol.FollowAsync( input, owner.UpdateMonitors, stop ).ConfigureAwait( false );
            }
            else
            {
                await PngPickerProtocol.WaitForEndOfInputAsync( input, stop ).ConfigureAwait( false );
            }

            if ( !stop.IsCancellationRequested )
            {
                owner.End( );
            }
        }
        catch ( OperationCanceledException ) when ( stop.IsCancellationRequested )
        {
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            await Console
                .Error.WriteLineAsync( "Fallback picker liveness watch failed: " + error.Message )
                .ConfigureAwait( false );

            owner.End( );
        }
    }

    internal static void Emit( PngPickerMessage message )
    {
        Console.WriteLine( PngPickerProtocol.Write( message ) );
        Console.Out.Flush( );
    }

    internal static void Emit( MonitorDiscoveryRequest request )
    {
        Console.WriteLine( MonitorDiscoveryProtocol.Write( request ) );
        Console.Out.Flush( );
    }
}

/// <summary>Whether the companion's owner has ended; its end shuts the companion's application down.</summary>
internal sealed class PickerOwner
{
    internal Func<Task>? BeforeExit { get; set; }

    internal MonitorDiscovery? Monitors { get; private set; }

    internal event Action<MonitorDiscovery>? MonitorsChanged;

    internal void UpdateMonitors( MonitorDiscovery discovery ) => Dispatcher.UIThread.Post( ( ) =>
    {
        Monitors = discovery;
        MonitorsChanged?.Invoke( discovery );
    } );

    private int _ended;

    internal bool Ended => Volatile.Read( ref _ended ) != 0;

    internal void End( )
    {
        Interlocked.Exchange( ref _ended, 1 );
        Dispatcher.UIThread.Post( async ( ) =>
        {
            try
            {
                if ( BeforeExit is { } drain )
                {
                    await drain( );
                }
            }
            finally
            {
                if ( Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime )
                {
                    lifetime.Shutdown( 1 );
                }
            }
        } );
    }
}
