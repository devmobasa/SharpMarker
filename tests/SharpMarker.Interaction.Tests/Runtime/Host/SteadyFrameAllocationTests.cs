using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Absolute budgets for what runs at frame rate with nothing pressed or a plain Pen stroke under way: the stroke's frames, a buttonless
/// hover, frames with a selection, and ticks while the toolbar fades or nothing is due. Each measures a hundred steps after twenty warm ones;
/// the inputs are made before measuring and go straight to the controller, so only handling them counts. Handling a hover motion or a tick
/// allocates nothing, as the idle loop does, and a frame no more than its display list once nothing it shows changed.
/// </summary>
public sealed class SteadyFrameAllocationTests( ITestOutputHelper output )
{
    private const int WarmSteps = 20;

    private const int Steps = 100;

    /// <summary>A frame at 60 Hz, as the owner loop ticks through an animation.</summary>
    private const int FrameMs = 16;

    private const long PenFramesBudget = 77_824;

    /// <summary>Handling a hover motion, a tick with nothing due and a tick of the toolbar's fade allocates nothing.</summary>
    private const long HoverInputBudget = 0;

    /// <summary>The hover's frames: a display list of about 45 nodes each, nothing more.</summary>
    private const long HoverFramesBudget = 40_960;

    /// <summary>Frames with a selection: a display list of about 60 nodes each, nothing more.</summary>
    private const long SelectionFramesBudget = 55_296;

    private const long IdleTicksBudget = 0;

    /// <summary>The idle fade's 300 ms, at the 16 ms frames it asks for.</summary>
    private const int FadeTicks = 18;

    private const long FadeTicksBudget = 0;

    private const long FadeFramesBudget = 86_016;

    [Fact]
    public void APlainPenStrokesMotionsAndFramesHaveAnAbsoluteBudget( )
    {
        var bytes = Least( PenFrames );
        output.WriteLine( $"{Steps} Pen motions with frames: {bytes} bytes" );
        Assert.True( bytes <= PenFramesBudget, $"{bytes} bytes" );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AButtonlessHoverHasAnAbsoluteBudget( bool frames )
    {
        var bytes = Least( ( ) => Hover( frames ) );
        var budget = frames ? HoverFramesBudget : HoverInputBudget;
        output.WriteLine( $"{Steps} hover motions{(frames ? " with frames" : "")}: {bytes} bytes" );
        Assert.True( bytes <= budget, $"{bytes} bytes" );
    }

    [Fact]
    public void SteadyFramesWithASelectionHaveAnAbsoluteBudget( )
    {
        var bytes = Least( SelectionFrames );
        output.WriteLine( $"{Steps} frames with a selection: {bytes} bytes" );
        Assert.True( bytes <= SelectionFramesBudget, $"{bytes} bytes" );
    }

    [Fact]
    public void TicksWithNothingDueHaveAnAbsoluteBudget( )
    {
        var bytes = Least( IdleTicks );
        output.WriteLine( $"{Steps} ticks with nothing due: {bytes} bytes" );
        Assert.True( bytes <= IdleTicksBudget, $"{bytes} bytes" );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void TicksWhileTheToolbarFadesHaveAnAbsoluteBudget( bool frames )
    {
        var bytes = Least( ( ) => Fade( frames ) );
        var budget = frames ? FadeFramesBudget : FadeTicksBudget;
        output.WriteLine( $"{FadeTicks} fade ticks{(frames ? " with frames" : "")}: {bytes} bytes" );
        Assert.True( bytes <= budget, $"{bytes} bytes" );
    }

    /// <summary>The least of three runs after one that warmed the path, each in a scenario of its own, as the dodge tests measure.</summary>
    private static long Least( Func<long> run )
    {
        run( );

        return Enumerable
            .Range( 0, 3 )
            .Min( _ => run( ) );
    }

    private static long PenFrames( )
    {
        var s = GestureBoundaryAllocationTests.Start( 10, 1 );
        s.Press( 300, 300 );
        for ( var step = 0; step < WarmSteps; step++ )
        {
            s.Move( 300 + step, 300 );
            s.App.Build( );
        }

        var motions = Enumerable
            .Range( 0, Steps )
            .Select( step => s.MotionTo( new( 320 + step * 2, 300 + step % 7 ) ) )
            .ToArray( );

        var before = GC.GetAllocatedBytesForCurrentThread( );
        foreach ( var motion in motions )
        {
            s.App.Handle( motion );
            s.App.Build( );
        }

        return GC.GetAllocatedBytesForCurrentThread( ) - before;
    }

    private static long Hover( bool frames )
    {
        var s = GestureBoundaryAllocationTests.Start( 10, 1 );
        for ( var step = 0; step < WarmSteps; step++ )
        {
            s.Move( 300 + step % 2, 300 );
            s.App.Build( );
        }

        var motions = Enumerable
            .Range( 0, Steps )
            .Select( step => s.MotionTo( new( 300 + step % 2, 300 ) ) )
            .ToArray( );

        var before = GC.GetAllocatedBytesForCurrentThread( );
        foreach ( var motion in motions )
        {
            s.App.Handle( motion );
            if ( frames )
            {
                s.App.Build( );
            }
        }

        return GC.GetAllocatedBytesForCurrentThread( ) - before;
    }

    private static long SelectionFrames( )
    {
        var s = GestureBoundaryAllocationTests
            .Start( 10, 1 )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectNextObject );

        Assert.Single( s.App.State.Selection );
        for ( var step = 0; step < WarmSteps; step++ )
        {
            s.App.Build( );
        }

        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var step = 0; step < Steps; step++ )
        {
            s.App.Build( );
        }

        return GC.GetAllocatedBytesForCurrentThread( ) - before;
    }

    private static long IdleTicks( )
    {
        var s = Scenario.Start( Scenario.StillToolbar( ) );
        for ( var step = 0; step < WarmSteps; step++ )
        {
            s.Advance( FrameMs );
        }

        return Ticks( s, Steps, frames: false );
    }

    /// <summary>Ticks through the toolbar's idle dimming, which starts four seconds after the overlay shows.</summary>
    private static long Fade( bool frames )
    {
        var s = Scenario.Start( );
        s.Advance( 4000 );
        s.App.Build( );

        return Ticks( s, FadeTicks, frames );
    }

    /// <summary>Ticks a frame apart, made before measuring, each after the clock reached it, as the owner loop sends them.</summary>
    private static long Ticks( Scenario s, int count, bool frames )
    {
        var ticks = Enumerable
            .Range( 1, count )
            .Select( step => s.TickAfter( step * FrameMs ) )
            .ToArray( );

        var before = GC.GetAllocatedBytesForCurrentThread( );
        foreach ( var tick in ticks )
        {
            s.Wait( FrameMs );
            s.App.Handle( tick );
            if ( frames )
            {
                s.App.Build( );
            }
        }

        return GC.GetAllocatedBytesForCurrentThread( ) - before;
    }
}
