using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchHostAllocationTests( ITestOutputHelper output )
{
    private const int WarmSteps = 100;

    private const int Steps = 1000;

    [Fact]
    public void OneFingerHostMotionFitsTheSamePerFrameAllocationBudget( )
    {
        var config = new AppConfig { Toolbar = new( ) { Visible = false, IdleFade = false } };
        var options = new TouchRuntimeOptions( true, OneFingerMovesView: true );
        var app = new InteractionController( TouchTestConfig.WithOptions( config, options ), new ManualTimeProvider( ),
            new TestTextLayout( ), new( 800, 600 ) );
        app.Execute( CommandNames.ToggleWhiteboard );
        app.Handle( OneFrame( TouchPhase.Down, 300 ) );
        app.Handle( OneFrame( TouchPhase.Motion, 320 ) );
        for ( var index = 0; index < WarmSteps; index++ )
        {
            app.Handle( OneFrame( TouchPhase.Motion, 320 + index ) );
            OneBudget( );
        }

        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var index = 0; index < Steps; index++ )
        {
            app.Handle( OneFrame( TouchPhase.Motion, 320 + index ) );
        }

        var actual = GC.GetAllocatedBytesForCurrentThread( ) - before;
        before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var index = 0; index < Steps; index++ )
        {
            OneBudget( );
        }

        var budget = GC.GetAllocatedBytesForCurrentThread( ) - before;
        output.WriteLine( $"One finger Host: {actual} bytes; frame + sample + semantic update + viewport: {budget} bytes" );
        Assert.True( actual <= budget, $"One finger Host {actual} bytes exceeds {budget}" );
        Assert.Equal( new Vector2( -1019, 0 ), app.State.Viewport.Offset );
        Assert.Empty( app.State.Scene.Shapes );
    }

    private static TouchFrame OneFrame( TouchPhase phase, float x ) => new( 0, 1, 0,
        [new( 1, 42, new( x, 300 ), phase, 0, MathF.Abs( x - 300 ) )], Modifiers.None, true );

    private static void OneBudget( )
    {
        GC.KeepAlive( OneFrame( TouchPhase.Motion, 320 ) );
        GC.KeepAlive( new ViewGestureUpdated( 0, 1, new( "canvas" ), new( 400, 300 ), new( 401, 300 ), 1 ) );
        GC.KeepAlive( new Viewport( new( 800, 600 ) ) );
    }

    [Fact]
    public void ProductionHostMotionFitsTheFrameBufferUpdateAndViewportBudget( )
    {
        var config = new AppConfig { Toolbar = new( ) { Visible = false, IdleFade = false } };
        var app = new InteractionController( TouchTestConfig.WithOptions( config, new( true ) ), new ManualTimeProvider( ),
            new TestTextLayout( ), new( 800, 600 ) );
        app.Execute( CommandNames.ToggleWhiteboard );
        app.Handle( Frame( TouchPhase.Down, 300, 500 ) );
        app.Handle( Frame( TouchPhase.Motion, 280, 520 ) );
        for ( var index = 0; index < WarmSteps; index++ )
        {
            app.Handle( Frame( TouchPhase.Motion, 280 + index, 520 + index ) );
            Budget( );
        }

        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var index = 0; index < Steps; index++ )
        {
            app.Handle( Frame( TouchPhase.Motion, 280 + index, 520 + index ) );
        }

        var actual = GC.GetAllocatedBytesForCurrentThread( ) - before;
        before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var index = 0; index < Steps; index++ )
        {
            Budget( );
        }

        var budget = GC.GetAllocatedBytesForCurrentThread( ) - before;
        output.WriteLine( $"Production Host: {actual} bytes; frame + samples + semantic update + viewport: {budget} bytes" );
        Assert.True( actual <= budget, $"Production Host {actual} bytes exceeds {budget}" );
        Assert.InRange( (app.State.Viewport.ToScreen( new Point2( 400, 300 ) ) - new Point2( 1399, 300 )).Length, 0, 0.5f );
    }

    private static TouchFrame Frame( TouchPhase phase, float left, float right ) => new( 0, 1, 0,
        [new( 1, 42, new( left, 300 ), phase, 0, 0 ), new( 2, 42, new( right, 300 ), phase, 0, 0 )], Modifiers.None, true );

    private static void Budget( )
    {
        GC.KeepAlive( Frame( TouchPhase.Motion, 280, 520 ) );
        GC.KeepAlive( new ViewGestureUpdated( 0, 1, new( "canvas" ), new( 400, 300 ), new( 401, 300 ), 1 ) );
        GC.KeepAlive( new Viewport( new( 800, 600 ) ) );
    }
}
