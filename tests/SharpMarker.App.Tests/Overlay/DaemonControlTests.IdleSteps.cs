using System.Reflection;
using SharpMarker.App;
using SharpMarker.Config;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    private const int IdleSteps = 100;

    /// <summary>
    /// The application's own work around each step of a settled overlay allocates nothing, as the Wayland runtime's step does: the owner step
    /// that hands the runtime the result handler, and what follows each step, which follows the images and the background shown and
    /// publishes the tray. Each step here wakes for an object decode's retry that is due, with nothing to decode, so it paints no frame.
    /// </summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void SettledOwnerStepsAllocateNothing( bool board )
    {
        using var daemon = new Daemon( );
        if ( board )
        {
            daemon.Controller.Execute( CommandNames.ToggleWhiteboard );
        }

        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.PumpUntil( ( ) => false, TimeSpan.FromMilliseconds( 300 ) );
        var decodes = daemon.Content.Decodes;
        var retry = decodes.GetType( ).GetField( "_objectRetryAt", BindingFlags.Instance | BindingFlags.NonPublic )!;
        var due = ( object ) ( long? ) 0L;
        var step = daemon.Step( "StepOwner" );
        var after = daemon.Step( "AfterOwnerStep" );
        for ( var index = 0; index < IdleSteps; index++ )
        {
            retry.SetValue( decodes, due );
            step( );
            after( );
        }

        var bytes = 0L;
        for ( var index = 0; index < IdleSteps; index++ )
        {
            retry.SetValue( decodes, due );
            var before = GC.GetAllocatedBytesForCurrentThread( );
            step( );
            after( );
            bytes += GC.GetAllocatedBytesForCurrentThread( ) - before;
        }

        Assert.Equal( 0, bytes );
    }
}
