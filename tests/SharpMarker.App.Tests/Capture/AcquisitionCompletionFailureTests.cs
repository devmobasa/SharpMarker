using System.Reflection;
using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Images;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class AcquisitionCompletionFailureTests
{
    [Fact]
    [SupportedOSPlatform( "linux" )]
    public void ARemapFailureCannotDropTheCompanionsCompletionAndKeepItsHold( )
    {
        using var companion = new StandInTool( "exit 0\n", "SharpMarker.Configurator" );
        var entered = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var closed = new TaskCompletionSource<CompanionResult>( TaskCreationOptions.RunContinuationsAsynchronously );
        using var daemon = new DaemonControlTests.Daemon( companionDirectory: companion.Folder, launcher: ( _, stop ) =>
        {
            entered.TrySetResult( );

            return closed.Task.WaitAsync( stop );
        } );

        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.Run( daemon.Controller.Execute( CommandNames.OpenConfigurator ) );
        daemon.PumpUntil( ( ) => entered.Task.IsCompleted );
        Assert.True( entered.Task.IsCompleted );
        Assert.True( daemon.Controller.State.Operations.IsHeld( OperationHold.Overlay ) );

        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var host = typeof( WaylandOverlayRuntime ).GetProperty( "Toolbar", flags )!.GetValue( daemon.Overlay )!;
        var surface = host.GetType( ).GetProperty( "Surface", flags )!.GetValue( host )!;
        var changed = surface.GetType( ).GetField( "Changed", flags )!;
        var previous = ( Action? ) changed.GetValue( surface );
        var failed = false;
        changed.SetValue( surface, ( Action ) (( ) =>
        {
            failed = true;

            throw new IOException( "The remapping surface failed." );
        }) );

        try
        {
            closed.SetResult( new( null ) );
            daemon.PumpUntil( ( ) => failed );

            Assert.True( failed );
            Assert.False( daemon.Controller.State.Operations.IsHeld( OperationHold.Overlay ) );
            Assert.False( daemon.Controller.State.Operations.IsBusy( OperationSlot.Configurator ) );
        }
        finally
        {
            changed.SetValue( surface, previous );
        }
    }
}
