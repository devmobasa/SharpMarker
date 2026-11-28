using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every state of passthrough's drawing request against every event: each request, stop and exit replaces the last with the next
/// generation; a release ends only the held request of its own generation; one stroke is used by a laser trail pressed on the canvas
/// under it or by a history step it did not start with; and what one stroke keeps goes with it. Every other pair leaves the arm as it
/// was; none throws.
/// </summary>
public sealed class DrawingArmTests
{
    public static TheoryData<string, string, string> Transitions
    {
        get
        {
            var rows = new TheoryData<string, string, string>( );
            foreach ( var (state, results) in Expected )
            {
                for ( var index = 0; index < Events.Length; index++ )
                {
                    rows.Add( state, Events[index], results[index] );
                }
            }

            return rows;
        }
    }

    [Theory]
    [MemberData( nameof( Transitions ) )]
    public void EachEventLeadsFromEachStateWhereTheTableSays( string state, string change, string expected )
    {
        var step = State( state )
            .After( Event( change ) );

        Assert.Equal( expected, Describe( step ) );
    }

    [Fact]
    public void TheTableListsEveryStateAgainstEveryEvent( )
    {
        Assert.Equal( [Off, Held, Sticky, OneStroke, LaserDown], Expected.Keys );
        Assert.All( Expected.Values, results => Assert.Equal( Events.Length, results.Length ) );
    }

    private static readonly HistoryStep First = Step( "first" );

    private static readonly HistoryStep Second = Step( "second" );

    private static readonly HistoryStep Drawn = Step( "drawn" );

    private static readonly HashSet<HistoryStep> OneStep = new( [First], ReferenceEqualityComparer.Instance );

    private static readonly HashSet<HistoryStep> TwoSteps = new( [First, Second], ReferenceEqualityComparer.Instance );

    private static readonly string[] Events =
    [
        HeldRequested, StickyRequested, StrokeArmed, ReleasedOwn, ReleasedOlder, Stopped, Left, LaserPressedOnCanvas, LaserPressedElsewhere,
        LaserReleased, LaserOff, SettledOld, SettledNew
    ];

    private static readonly Dictionary<string, string[]> Expected = new( )
    {
        [Off] = [Held6, Sticky6, Armed6, Off5, Off5, Off6Stops, Off6, Off5, Off5, Off5, Off5, Off5, Off5],
        [Held] = [Held6, Sticky6, Armed6, Off6Stops, Held5, Off6Stops, Off6, Held5, Held5, Held5, Held5, Held5, Held5],
        [Sticky] = [Held6, Sticky6, Armed6, Sticky5, Sticky5, Off6Stops, Off6, Sticky5, Sticky5, Sticky5, Sticky5, Sticky5, Sticky5],
        [OneStroke] =
        [
            Held6, Sticky6, Armed6, OneStroke5, OneStroke5, Off6Stops, Off6, OneStroke5Down, OneStroke5, OneStroke5, OneStroke5, OneStroke5,
            Off6Drawn
        ],
        [LaserDown] =
        [
            Held6, Sticky6, Armed6Down, OneStroke5Down, OneStroke5Down, Off6Stops, Off6, OneStroke5Down, OneStroke5, Off6Drawn, OneStroke5,
            OneStroke5Down, Off6Drawn
        ]
    };

    private static HistoryStep Step( string label ) => new( label, Scene.Create( "Before" ), Scene.Create( "After" ) );

    private static DrawingArm State( string state ) => state switch
    {
        Held => new DrawingArm.Held( 5 ),
        Sticky => new DrawingArm.Sticky( 5 ),
        OneStroke => new DrawingArm.OneStroke( 5, OneStep, false ),
        LaserDown => new DrawingArm.OneStroke( 5, OneStep, true ),
        _ => new DrawingArm.Off( 5 )
    };

    private static DrawingEvent Event( string change ) => change switch
    {
        HeldRequested => DrawingEvent.Hold,
        StickyRequested => DrawingEvent.Stick,
        StrokeArmed => new DrawingEvent.StrokeArmed( TwoSteps ),
        ReleasedOwn => new DrawingEvent.Released( 5 ),
        ReleasedOlder => new DrawingEvent.Released( 4 ),
        Stopped => DrawingEvent.Stop,
        Left => DrawingEvent.Leave,
        LaserPressedOnCanvas => new DrawingEvent.LaserPressed( true ),
        LaserPressedElsewhere => new DrawingEvent.LaserPressed( false ),
        LaserReleased => DrawingEvent.LaserUp,
        LaserOff => DrawingEvent.NotLaser,
        SettledOld => new DrawingEvent.Settled( First ),
        _ => new DrawingEvent.Settled( Drawn )
    };

    private static string Describe( DrawingStep step )
    {
        var arm = step.Next switch
        {
            DrawingArm.Held held => "held " + held.Generation,
            DrawingArm.Sticky sticky => "sticky " + sticky.Generation,
            DrawingArm.OneStroke { LaserDown: true } stroke => "one stroke " + stroke.Generation + " over " + stroke.Base.Count + ", laser down",
            DrawingArm.OneStroke stroke => "one stroke " + stroke.Generation + " over " + stroke.Base.Count,
            _ => "off " + step.Next.Generation
        };

        var work = step.Work switch
        {
            DrawingWork.Stop => Stops,
            DrawingWork.StrokeDrawn => StrokeDrawn,
            _ => ""
        };

        return arm + work;
    }

    private const string Off = "off";

    private const string Held = "held";

    private const string Sticky = "sticky";

    private const string OneStroke = "one stroke";

    private const string LaserDown = "one stroke with the laser down";

    private const string Stops = "; stops";

    private const string StrokeDrawn = "; one stroke drawn";

    private const string Off5 = "off 5";

    private const string Off6 = "off 6";

    private const string Off6Stops = Off6 + Stops;

    private const string Off6Drawn = Off6 + StrokeDrawn;

    private const string Held5 = "held 5";

    private const string Held6 = "held 6";

    private const string Sticky5 = "sticky 5";

    private const string Sticky6 = "sticky 6";

    private const string OneStroke5 = "one stroke 5 over 1";

    private const string OneStroke5Down = "one stroke 5 over 1, laser down";

    private const string Armed6 = "one stroke 6 over 2";

    private const string Armed6Down = "one stroke 6 over 2, laser down";

    private const string HeldRequested = "held requested";

    private const string StickyRequested = "sticky requested";

    private const string StrokeArmed = "one stroke armed";

    private const string ReleasedOwn = "released, generation 5";

    private const string ReleasedOlder = "released, generation 4";

    private const string Stopped = "stopped";

    private const string Left = "left passthrough";

    private const string LaserPressedOnCanvas = "laser pressed on the canvas";

    private const string LaserPressedElsewhere = "laser pressed on a panel";

    private const string LaserReleased = "laser released";

    private const string LaserOff = "an input without the laser";

    private const string SettledOld = "settled on a step from before";

    private const string SettledNew = "settled on a new step";
}
