using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

public sealed class OneFingerTouchAdapterTests
{
    [Fact]
    public void DownMovesBeforePressAndMotionAndReleaseKeepTheirMetadata( )
    {
        var adapter = new OneFingerTouchAdapter( );
        var down = adapter.Translate( new( 7, 42, new( 100, 120 ), TouchPhase.Down, 10, 0 ), 1, Modifiers.Shift );

        Assert.Equal( new PointerMoved( 10, new( 100, 120 ), PointerButtons.None, Modifiers.Shift ) { Origin = PointerOrigin.Touch }, down.First );
        Assert.Equal( new PointerButton( 10, new( 100, 120 ), MouseButton.Left, true, Modifiers.Shift ) { Origin = PointerOrigin.Touch }, down.Second );

        Assert.Equal( default, adapter.Translate( new( 7, 42, new( 150, 160 ), TouchPhase.Motion, 19, 64 ), 1, Modifiers.Ctrl ) );
        var motion = adapter.CompleteFrame( 20, 1, Modifiers.Ctrl );
        Assert.Equal( new PointerMoved( 20, new( 150, 160 ), PointerButtons.Left, Modifiers.Ctrl ) { Origin = PointerOrigin.Touch }, motion.First );
        Assert.Null( motion.Second );

        // Up carries no new position: release uses the last translated position.
        var up = adapter.Translate( new( 7, 42, new( 999, 999 ), TouchPhase.Up, 30, 64 ), 1, Modifiers.Alt );
        Assert.Equal( new PointerButton( 30, new( 150, 160 ), MouseButton.Left, false, Modifiers.Alt ) { Origin = PointerOrigin.Touch }, up.First );
        Assert.Null( up.Second );
    }

    [Fact]
    public void SecondaryChangesAndStaleSequencesCannotAffectTheOwner( )
    {
        var adapter = new OneFingerTouchAdapter( );
        adapter.Translate( Sample( 1, TouchPhase.Down ), 1, Modifiers.None );
        Assert.Equal( default, adapter.Translate( Sample( 2, TouchPhase.Down ), 1, Modifiers.None ) );
        Assert.Equal( default, adapter.Translate( Sample( 2, TouchPhase.Motion ), 1, Modifiers.None ) );
        Assert.Equal( default, adapter.Translate( Sample( 2, TouchPhase.Up ), 1, Modifiers.None ) );
        Assert.Equal( default, adapter.Translate( Sample( 1, TouchPhase.Up ), 2, Modifiers.None ) );
        Assert.Equal( default, adapter.Cancel( new( 0, 2, TouchCancelReason.Compositor, false ) ) );
        adapter.Translate( Sample( 1, TouchPhase.Motion ), 1, Modifiers.None );
        Assert.IsType<PointerMoved>( adapter.CompleteFrame( 1, 1, Modifiers.None ).First );
    }

    [Fact]
    public void IgnoredFingersNeverPromoteButAFreshDownCanOwnAfterTheLift( )
    {
        var adapter = new OneFingerTouchAdapter( );
        adapter.Translate( Sample( 1, TouchPhase.Down ), 1, Modifiers.None );
        adapter.Translate( Sample( 2, TouchPhase.Down ), 1, Modifiers.None );
        adapter.Translate( Sample( 1, TouchPhase.Up ), 1, Modifiers.None );

        Assert.Equal( default, adapter.Translate( Sample( 2, TouchPhase.Motion ), 1, Modifiers.None ) );
        Assert.IsType<PointerButton>( adapter.Translate( Sample( 1, TouchPhase.Down ), 1, Modifiers.None ).Second );
        Assert.Equal( default, adapter.Translate( Sample( 2, TouchPhase.Up ), 1, Modifiers.None ) );
        Assert.IsType<PointerButton>( adapter.Translate( Sample( 1, TouchPhase.Up ), 1, Modifiers.None ).First );
    }

    [Theory]
    [InlineData( TouchCancelReason.Compositor, false )]
    [InlineData( TouchCancelReason.Compositor, true )]
    [InlineData( TouchCancelReason.DeviceLost, false )]
    [InlineData( TouchCancelReason.PenTakeover, true )]
    [InlineData( TouchCancelReason.SurfaceGone, false )]
    [InlineData( TouchCancelReason.Overflow, true )]
    [InlineData( TouchCancelReason.SurfaceRetargeted, false )]
    [InlineData( TouchCancelReason.SurfaceRetargeted, true )]
    public void CancelIsImmediateAndResetsTheAdapter( TouchCancelReason reason, bool pointerRemains )
    {
        var adapter = new OneFingerTouchAdapter( );
        adapter.Translate( Sample( 1, TouchPhase.Down ), 1, Modifiers.None );
        adapter.Translate( new( 1, 42, new( 150, 120 ), TouchPhase.Motion, 49, 50 ), 1, Modifiers.None );
        var canceled = adapter.Cancel( new( 50, 1, reason, pointerRemains ) );
        InputEvent expected;
        if ( pointerRemains )
        {
            expected = new PointerCanceled( 50 ) { Origin = PointerOrigin.Touch };
        }
        else
        {
            expected = new PointerLeft( 50 ) { Origin = PointerOrigin.Touch };
        }

        Assert.Equal( expected, canceled.First );
        Assert.Null( canceled.Second );
        Assert.Equal( default, adapter.Translate( Sample( 1, TouchPhase.Up ), 1, Modifiers.None ) );
        Assert.Equal( default, adapter.Cancel( new( 51, 1, reason, pointerRemains ) ) );
        Assert.IsType<PointerButton>( adapter.Translate( Sample( 1, TouchPhase.Down ), 2, Modifiers.None ).Second );
    }

    [Fact]
    public void MotionBeforeSecondaryTransitionsWaitsForTheBoundaryAndOwningUpFlushesOnce( )
    {
        var adapter = new OneFingerTouchAdapter( );
        adapter.Translate( Sample( 1, TouchPhase.Down ), 1, Modifiers.None );
        Assert.Equal( default, adapter.Translate( new( 1, 42, new( 130, 120 ), TouchPhase.Motion, 1, 30 ), 1, Modifiers.None ) );
        Assert.Equal( default, adapter.Translate( Sample( 2, TouchPhase.Down ), 1, Modifiers.None ) );
        Assert.Equal( default, adapter.Translate( Sample( 2, TouchPhase.Up ), 1, Modifiers.None ) );
        var boundary = adapter.CompleteFrame( 4, 1, Modifiers.Shift );

        Assert.Equal( new PointerMoved( 4, new( 130, 120 ), PointerButtons.Left, Modifiers.Shift ) { Origin = PointerOrigin.Touch }, boundary.First );
        Assert.Null( boundary.Second );
        Assert.Equal( default, adapter.CompleteFrame( 5, 1, Modifiers.None ) );
        adapter.Translate( new( 1, 42, new( 140, 120 ), TouchPhase.Motion, 6, 40 ), 1, Modifiers.None );
        var up = adapter.Translate( Sample( 1, TouchPhase.Up ), 1, Modifiers.None );

        Assert.Equal( new Point2( 140, 120 ), Assert.IsType<PointerMoved>( up.First ).Position );
        Assert.Equal( new Point2( 140, 120 ), Assert.IsType<PointerButton>( up.Second ).Position );
        Assert.Equal( default, adapter.CompleteFrame( 7, 1, Modifiers.None ) );
    }

    [Fact]
    public void PageEdgeSettlesAtTheLastMotionRatherThanAbandoningTheStroke( )
    {
        var adapter = new OneFingerTouchAdapter( );
        adapter.Translate( Sample( 1, TouchPhase.Down ), 1, Modifiers.None );
        adapter.Translate( new( 1, 42, new( 299, 120 ), TouchPhase.Motion, 2, 199 ), 1, Modifiers.Shift );
        var edge = adapter.Cancel( new( 3, 1, TouchCancelReason.PageEdge, false, Modifiers.Shift ) );

        Assert.Equal( new PointerMoved( 3, new( 299, 120 ), PointerButtons.Left, Modifiers.Shift ) { Origin = PointerOrigin.Touch }, edge.First );
        Assert.Equal( new PointerButton( 3, new( 299, 120 ), MouseButton.Left, false, Modifiers.Shift ) { Origin = PointerOrigin.Touch }, edge.Second );
    }

    private static TouchSample Sample( int id, TouchPhase phase ) => new( id, 42, new( 100, 120 ), phase, 0, 0 );
}
