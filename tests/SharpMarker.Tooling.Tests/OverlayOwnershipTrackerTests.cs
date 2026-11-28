using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class OverlayOwnershipTrackerTests
{
    private const string MappedTrace = """
                                       wl_output#8.name("TEST")
                                       get_layer_surface(new id zwlr_layer_surface_v1#20, wl_surface#3, wl_output#8, 3, "wayscriber")
                                       zwlr_layer_surface_v1#20.configure(9, 640, 360)
                                       zwlr_layer_surface_v1#20.ack_configure(9)
                                       wl_surface#3.attach(wl_buffer#6, 0, 0)
                                       wl_surface#3.frame(new id wl_callback#7)
                                       wl_surface#3.commit()
                                       wl_callback#7.done(100)
                                       wl_keyboard#2.enter(11, wl_surface#3, array[0])

                                       """;

    private const string OrdinaryFrames = """
                                          wl_surface#3.attach(wl_buffer#6, 0, 0)
                                          wl_surface#3.damage_buffer(0, 0, 640, 360)
                                          wl_surface#3.frame(new id wl_callback#30)
                                          wl_surface#3.commit()
                                          wl_callback#30.done(200)
                                          wl_display#1.delete_id(30)

                                          """;

    private static (OverlayOwnershipTracker Tracker, string Path) Ready( Workspace work )
    {
        var path = work.Write( "overlay.trace", MappedTrace );
        var tracker = new OverlayOwnershipTracker( "TEST", 640, 360 );
        Assert.Equal( new OverlayReadiness( true, true, 3 ), tracker.Current( path ) );

        return (tracker, path);
    }

    [Theory]
    [InlineData( "mapping-startup.trace", 1920, 1080 )]
    [InlineData( "", 640, 360 )]
    public void EveryAppendedLineGivesTheSameReadinessAsAFullProof( string fixture, int width, int height )
    {
        using var work = new Workspace( );
        var trace = fixture.Length == 0
            ? MappedTrace + OrdinaryFrames + "wl_keyboard#2.leave(12, wl_surface#3)\n"
            : File.ReadAllText( Path.Combine( AppContext.BaseDirectory, "Fixtures", fixture ) );

        var path = work.Write( "overlay.trace", "" );
        var tracker = new OverlayOwnershipTracker( "TEST", width, height );
        var written = "";
        var ready = false;

        foreach ( var line in trace.Split( '\n' ) )
        {
            var appended = line + "\n";
            File.AppendAllText( path, appended );
            written += appended;
            var current = tracker.Current( path );
            Assert.Equal( OverlayProof.Read( written, "TEST", width, height ), current );
            ready |= current.KeyboardOwned;
        }

        Assert.True( ready );
    }

    [Fact]
    public void OrdinaryFramesWhileReadyDoNotRepeatTheFullProof( )
    {
        using var work = new Workspace( );
        var (tracker, path) = Ready( work );
        var proofs = tracker.FullProofs;

        for ( var frame = 0; frame < 20; frame++ )
        {
            File.AppendAllText( path, OrdinaryFrames.Replace( "#30", "#" + (30 + frame), StringComparison.Ordinal ) );
            Assert.Equal( new OverlayReadiness( true, true, 3 ), tracker.Current( path ) );
        }

        Assert.Equal( proofs, tracker.FullProofs );
    }

    [Theory]
    [InlineData( "wl_keyboard#2.leave(12, wl_surface#3)" )]
    [InlineData( "wl_surface#3.attach(nil, 0, 0)" )]
    [InlineData( "wl_surface#3.destroy()" )]
    [InlineData( "zwlr_layer_surface_v1#20.closed()" )]
    [InlineData( "wl_display#1.get_registry(new id wl_registry#40)" )]
    [InlineData( "zwlr_layer_surface_v1#20.configure(10, 640, 360)" )]
    public void ARevokingEventForcesAFullProofThatRetiresKeyboardOwnership( string revoking )
    {
        using var work = new Workspace( );
        var (tracker, path) = Ready( work );
        var proofs = tracker.FullProofs;
        File.AppendAllText( path, OrdinaryFrames + revoking + "\n" );

        var current = tracker.Current( path );

        Assert.Equal( proofs + 1, tracker.FullProofs );
        Assert.False( current.KeyboardOwned );
        Assert.Equal( OverlayProof.Read( File.ReadAllText( path ), "TEST", 640, 360 ), current );
    }

    [Fact]
    public void AMarkerSplitAcrossTwoReadsStillRevokesOwnership( )
    {
        using var work = new Workspace( );
        var (tracker, path) = Ready( work );
        var proofs = tracker.FullProofs;
        File.AppendAllText( path, OrdinaryFrames + "wl_keyboard#2.lea" );
        Assert.Equal( new OverlayReadiness( true, true, 3 ), tracker.Current( path ) );
        Assert.Equal( proofs, tracker.FullProofs );

        File.AppendAllText( path, "ve(12, wl_surface#3)\n" );

        Assert.Equal( new OverlayReadiness( true, false, 3 ), tracker.Current( path ) );
        Assert.Equal( proofs + 1, tracker.FullProofs );
    }

    [Fact]
    public void ANewPathOrATruncatedFileResetsTheTracker( )
    {
        using var work = new Workspace( );
        var (tracker, path) = Ready( work );
        var other = work.Write( "next.trace", MappedTrace.Replace( "wl_keyboard#2.enter(11, wl_surface#3, array[0])", "", StringComparison.Ordinal ) );
        var proofs = tracker.FullProofs;

        Assert.Equal( new OverlayReadiness( true, false, 3 ), tracker.Current( other ) );
        Assert.Equal( proofs + 1, tracker.FullProofs );
        Assert.Equal( new OverlayReadiness( true, true, 3 ), tracker.Current( path ) );
        Assert.Equal( proofs + 2, tracker.FullProofs );

        // A shorter file is a new recording; nothing from the earlier proof carries over.
        File.WriteAllText( path, "wl_output#8.name(\"TEST\")\n" );
        Assert.Equal( new OverlayReadiness( false, false, null ), tracker.Current( path ) );
        Assert.Equal( proofs + 3, tracker.FullProofs );
        File.Delete( path );
        Assert.Equal( new OverlayReadiness( false, false, null ), tracker.Current( path ) );
        Assert.Equal( new OverlayReadiness( false, false, null ), tracker.Current( "" ) );
    }
}
