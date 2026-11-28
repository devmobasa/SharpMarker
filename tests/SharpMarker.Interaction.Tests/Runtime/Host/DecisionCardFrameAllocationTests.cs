using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A Decision card waits while the owner draws, so it keeps its nodes from frame to frame: a Pen stroke's motions and frames with the
/// configuration card open allocate no more than the same stroke without it, apart from the card's share of each frame's display list.
/// Each run measures a hundred steps after twenty warm ones, as the steady frame budgets do.
/// </summary>
public sealed class DecisionCardFrameAllocationTests( ITestOutputHelper output )
{
    private const int WarmSteps = 20;

    private const int Steps = 100;

    private const string CardOwner = "recoveries";

    /// <summary>The configuration card's panel, warning bar, heading, details, Settings and Later.</summary>
    private const int CardNodes = 6;

    /// <summary>What each of the card's nodes adds to a frame's display list: one reference.</summary>
    private const int NodeReferenceBytes = 8;

    [Fact]
    public void APenStrokesFramesUnderAnOpenDecisionCardAddOnlyItsNodesToEachDisplayList( )
    {
        var without = Least( ( ) => PenFrames( card: false ) );
        var with = Least( ( ) => PenFrames( card: true ) );
        var budget = Steps * CardNodes * NodeReferenceBytes;

        output.WriteLine( $"{Steps} Pen motions with frames: {without} bytes without the card, {with} bytes with it" );
        Assert.True( with - without <= budget, $"The open card added {with - without} bytes to {Steps} frames; its nodes allow {budget}." );
    }

    /// <summary>The least of three runs after one that warmed the path, each in a scenario of its own.</summary>
    private static long Least( Func<long> run )
    {
        run( );

        return Enumerable
            .Range( 0, 3 )
            .Min( _ => run( ) );
    }

    /// <summary>A Pen stroke across the middle of the output, well clear of the card at its bottom left, so the card never dodges.</summary>
    private static long PenFrames( bool card )
    {
        var s = GestureBoundaryAllocationTests.Start( 10, 1 );
        if ( card )
        {
            ShowConfigurationProblem( s );
        }

        Assert.Equal( card, s
            .App.Build( )
            .Any( node => node.Key.Owner == CardOwner ) );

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

    /// <summary>A configuration file that could not be read: a problem, with a warning bar beside a heading over its details.</summary>
    private static void ShowConfigurationProblem( Scenario s )
    {
        var notice = new ConfigurationFileNotice( "config.json", SettingsError.Io, true );
        s.App.ShowDecision( new( DecisionKind.Configuration, "config", notice, DecisionResolution.Settings ) );
    }
}
