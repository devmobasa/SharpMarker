using System.Globalization;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every state of a drag in the boards and pages panel against every event: a press holds a page or board, moving far enough drags it,
/// the pointer, the wheel and Alt aim it, a page over another board opens that board once, and a release, a cancel or a press ends it.
/// A change of the session ends a drag but not a press not yet dragged. The cards move whenever what letting go would do changes or a
/// drag ends. Every other pair leaves the state as it was; none throws.
/// </summary>
public sealed class PanelDragTests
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
        Assert.Equal( [None, Held, Dragging, OverBoard, Sprung], Expected.Keys );
        Assert.All( Expected.Values, results => Assert.Equal( Events.Length, results.Length ) );
    }

    private static readonly PanelItem Page = PanelItem.OfPage( Scene.Create( "Page" ) );

    private static readonly PanelItem Board = PanelItem.OfBoard( BoardId.Blackboard );

    private static readonly Point2 PressedAt = new( 100, 100 );

    private static readonly Point2 DraggedAt = new( 120, 100 );

    private static readonly PanelDrop OntoBoard = new( new( false, 1 ), BoardId.Whiteboard );

    private static readonly string[] Events =
    [
        Pressed, PressedNothing, MovedALittle, MovedFar, MovedOverBoard, AltChanged, WheelMoved, Released, Cancelled, SessionChanged, TickedEarly,
        Ticked
    ];

    private static readonly Dictionary<string, string[]> Expected = new( )
    {
        [None] = [HeldBoard, NoneLeft, NoneLeft, NoneLeft, NoneLeft, NoneLeft, NoneLeft, NoneLeft, NoneLeft, NoneLeft, NoneLeft, NoneLeft],
        [Held] =
        [
            HeldBoard, NoneLeft, HeldPage, "dragging Page at 110,100; click forgotten",
            "dragging Page at 110,100 onto the board, which opens at 2000; cards move; click forgotten", HeldPage, HeldPage, NoneLeft, NoneLeft,
            HeldPage, HeldPage, HeldPage
        ],
        [Dragging] =
        [
            HeldBoardCardsMove, NoneCardsMove, "dragging Page at 102,102", "dragging Page at 110,100",
            "dragging Page at 110,100 onto the board, which opens at 2000; cards move",
            "dragging Page at 120,100 to copy onto the board, which opens at 2000; cards move", "dragging Page at 130,100", NoneCardsMove,
            NoneCardsMove, NoneCardsMove, "dragging Page at 120,100", "dragging Page at 120,100"
        ],
        [OverBoard] =
        [
            HeldBoardCardsMove, NoneCardsMove, "dragging Page at 102,102; cards move", "dragging Page at 110,100; cards move",
            "dragging Page at 110,100 onto the board, which opens at 1000",
            "dragging Page at 120,100 to copy onto the board, which opens at 1000; cards move", "dragging Page at 130,100; cards move",
            NoneCardsMove, NoneCardsMove, NoneCardsMove, "dragging Page at 120,100 onto the board, which opens at 1000",
            "dragging Page at 120,100 onto the board, opened; browses the board"
        ],
        [Sprung] =
        [
            HeldBoardCardsMove, NoneCardsMove, "dragging Page at 102,102; cards move", "dragging Page at 110,100; cards move",
            "dragging Page at 110,100 onto the board, opened", "dragging Page at 120,100 to copy onto the board, opened; cards move",
            "dragging Page at 130,100; cards move", NoneCardsMove, NoneCardsMove, NoneCardsMove, "dragging Page at 120,100 onto the board, opened",
            "dragging Page at 120,100 onto the board, opened"
        ]
    };

    private static PanelDrag State( string state ) => state switch
    {
        Held => new PanelDrag.Held( Page, PressedAt ),
        Dragging => new PanelDrag.Dragging( Page, DraggedAt, null, null ),
        OverBoard => new PanelDrag.Dragging( Page, DraggedAt, OntoBoard, new( BoardId.Whiteboard, 1000 ) ),
        Sprung => new PanelDrag.Dragging( Page, DraggedAt, OntoBoard, new( BoardId.Whiteboard, null ) ),
        _ => PanelDrag.None
    };

    private static PanelDragEvent Event( string change ) => change switch
    {
        Pressed => new PanelDragEvent.Pressed( Board, new( 50, 50 ) ),
        PressedNothing => new PanelDragEvent.Pressed( null, new( 50, 50 ) ),
        MovedALittle => new PanelDragEvent.Moved( new( 102, 102 ), new( null, 2000 ) ),
        MovedFar => new PanelDragEvent.Moved( new( 110, 100 ), new( null, 2000 ) ),
        MovedOverBoard => new PanelDragEvent.Moved( new( 110, 100 ), new( OntoBoard, 2000 ) ),
        AltChanged => new PanelDragEvent.AltChanged( new( OntoBoard with { Copy = true }, 2000 ) ),
        WheelMoved => new PanelDragEvent.WheelMoved( new( 130, 100 ), new( null, 2000 ) ),
        Released => PanelDragEvent.Release,
        Cancelled => PanelDragEvent.Cancel,
        SessionChanged => PanelDragEvent.SessionChange,
        TickedEarly => new PanelDragEvent.Ticked( 999 ),
        _ => new PanelDragEvent.Ticked( 1000 )
    };

    private static string Describe( PanelDragStep step )
    {
        var text = step.Next switch
        {
            PanelDrag.Held held => $"held {Name( held.Item )} from {Where( held.At )}",
            PanelDrag.Dragging dragging => $"dragging {Name( dragging.Item )} at {Where( dragging.Point )}{Drop( dragging )}",
            _ => "none"
        };

        var moves = step.MoveCards ? "; cards move" : "";
        var forgets = step.ForgetClick ? "; click forgotten" : "";
        var browses = step.Browse == BoardId.Whiteboard ? "; browses the board" : "";

        return text + moves + forgets + browses;
    }

    private static string Name( PanelItem item ) => item.Page is { } page ? page.Name : item.Board.ToString( );

    private static string Where( Point2 point ) => string.Create( CultureInfo.InvariantCulture, $"{point.X},{point.Y}" );

    private static string Drop( PanelDrag.Dragging dragging )
    {
        var onto = dragging.Drop switch
        {
            { Board: not null, Copy: true } => " to copy onto the board",
            { Board: not null } => " onto the board",
            null => "",
            _ => " to a place"
        };

        var spring = dragging.Spring switch
        {
            { Due: { } due } => string.Create( CultureInfo.InvariantCulture, $", which opens at {due}" ),
            null => "",
            _ => ", opened"
        };

        return onto + spring;
    }

    private const string None = "none";

    private const string Held = "held";

    private const string Dragging = "dragging";

    private const string OverBoard = "over a board";

    private const string Sprung = "over a board it opened";

    private const string NoneLeft = "none";

    private const string NoneCardsMove = "none; cards move";

    private const string HeldPage = "held Page from 100,100";

    private const string HeldBoard = "held blackboard from 50,50";

    private const string HeldBoardCardsMove = "held blackboard from 50,50; cards move";

    private const string Pressed = "pressed on a board";

    private const string PressedNothing = "pressed on nothing";

    private const string MovedALittle = "moved a little";

    private const string MovedFar = "moved far";

    private const string MovedOverBoard = "moved over a board";

    private const string AltChanged = "alt changed";

    private const string WheelMoved = "wheel moved";

    private const string Released = "released";

    private const string Cancelled = "cancelled";

    private const string SessionChanged = "session changed";

    private const string TickedEarly = "ticked before the spring is due";

    private const string Ticked = "ticked when the spring is due";
}
