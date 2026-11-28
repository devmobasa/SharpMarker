using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class OverlayReadinessTests
{
    [Fact]
    public void RealStartupFrameBeforeAckProvesMappingAndKeyboardOwnership( )
    {
        var trace = File.ReadAllText( Path.Combine( AppContext.BaseDirectory, "Fixtures", "mapping-startup.trace" ) );
        Assert.Equal( new OverlayReadiness( true, true, 3 ), OverlayProof.Read( trace, "TEST", 1920, 1080 ) );
    }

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

    [Fact]
    public void TheSelectedOutputNeedsConfigureAckBufferCommitCallbackAndOwnKeyboardEnter( )
    {
        Assert.Equal( new OverlayReadiness( true, true, 3 ), OverlayProof.Read( MappedTrace, "TEST", 640, 360 ) );
        Assert.False( OverlayProof.Read( MappedTrace, "OTHER", 640, 360 )
            .Mapped );

        Assert.False( OverlayProof.Read( MappedTrace, "TEST", 800, 360 )
            .Mapped );

        foreach ( var remove in new[]
                 {
                     "zwlr_layer_surface_v1#20.ack_configure(9)", "wl_surface#3.attach(wl_buffer#6, 0, 0)", "wl_surface#3.commit()",
                     "wl_callback#7.done(100)"
                 } )
        {
            Assert.False( OverlayProof.Read( MappedTrace.Replace( remove, "", StringComparison.Ordinal ), "TEST", 640, 360 )
                .Mapped );
        }

        Assert.False( OverlayProof.Read( MappedTrace.Replace( "wl_keyboard#2.enter(11, wl_surface#3, array[0])", "", StringComparison.Ordinal ),
                "TEST", 640, 360 )
            .KeyboardOwned );
    }

    [Theory]
    [InlineData( "wl_surface#3.attach(nil, 0, 0)", false, false )]
    [InlineData( "wl_surface#3.destroy()", false, false )]
    [InlineData( "zwlr_layer_surface_v1#20.closed()", false, false )]
    [InlineData( "zwlr_layer_surface_v1#20.configure(10, 640, 360)", false, false )]
    [InlineData( "wl_keyboard#2.leave(12, wl_surface#3)", true, false )]
    [InlineData( "wl_keyboard#2.enter(12, wl_surface#4, array[0])", true, false )]
    [InlineData( "wl_display#1.get_registry(new id wl_registry#2)", false, false )]
    public void UnmapCloseReconfigureReconnectOrFocusChangeRetiresTheRelevantProof( string after, bool mapped, bool keyboard )
    {
        var state = OverlayProof.Read( MappedTrace + "\n" + after, "TEST", 640, 360 );

        Assert.Equal( mapped, state.Mapped );
        Assert.Equal( keyboard, state.KeyboardOwned );
    }

    [Fact]
    public void AColdViewMustPresentANewTargetFrameAfterZoomReady( )
    {
        var offset = MappedTrace.Length;
        var ready = MappedTrace + "\n[zoom-ready]\n";
        Assert.False( OverlayProof.ViewPresented( ready, "TEST", 640, 360, offset ) );
        var wrong = ready + "wl_surface#4.frame(new id wl_callback#40)\nwl_surface#4.commit()\nwl_callback#40.done(200)";
        Assert.False( OverlayProof.ViewPresented( wrong, "TEST", 640, 360, offset ) );
        var presented = ready + "wl_surface#3.frame(new id wl_callback#40)\nwl_surface#3.commit()\nwl_callback#40.done(200)";
        Assert.True( OverlayProof.ViewPresented( presented, "TEST", 640, 360, offset ) );
        Assert.False( OverlayProof.ViewPresented( presented + "\nwl_keyboard#2.leave(20, wl_surface#3)", "TEST", 640, 360, offset ) );
    }

    [Fact]
    public async Task OwnershipIsRecheckedBeforeEveryInputAndReleasesRemainPossibleAfterUnmapping( )
    {
        var sent = new List<string>( );
        var guard = new InputGuard( ( ) => new( sent.Count == 0, sent.Count == 0, 3 ), ( line, _ ) =>
        {
            sent.Add( line );

            return Task.CompletedTask;
        } );

        await Assert.ThrowsAsync<BaselineAborted>( ( ) => guard.Send( "key f\ndown", TestContext.Current.CancellationToken ) );
        Assert.Equal( new[] { "key f" }, sent );
        await guard.Send( "mods none\nup\nup middle\nup right\nbarrier release", TestContext.Current.CancellationToken );
        Assert.Equal( new[] { "key f", "mods none", "up", "up middle", "up right", "barrier release" }, sent );
    }

    [Fact]
    public void PhysicalEscapeAbortsButSyntheticTimestampZeroAndIncompleteLinesDoNot( )
    {
        using var work = new Workspace( );
        var log = work.Write( "trace", "wl_keyboard#2.key(1, 0, 1, 1)\n" );
        var escape = new EscapeTrace( log );
        Assert.False( escape.Read( ) );
        File.AppendAllText( log, "wl_keyboard#2.key(1, 500, 1, 1)" );
        Assert.False( escape.Read( ) );
        File.AppendAllText( log, "\n" );
        Assert.True( escape.Read( ) );
        Assert.True( escape.Read( ) );
    }
}
