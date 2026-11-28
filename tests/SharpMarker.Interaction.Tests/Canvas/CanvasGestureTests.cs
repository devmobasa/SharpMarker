using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every state of the canvas's pointer against every event: a press's edit binds its button and ends on that button's release, a bend
/// finished early leaves the button held until its release, a pan and a board's move follow the pointer and end as their own inputs say, and
/// a cancel ends anything. Every other pair leaves the state as it was; none throws.
/// </summary>
public sealed class CanvasGestureTests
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
    public void EachStateAnswersEachEventAsTheTableSays( string state, string change, string expected )
    {
        var after = State( state )
            .After( Event( change ) );

        Assert.Equal( expected, Describe( after ) );
        if ( after is CanvasGesture.Edit edit )
        {
            Assert.Same( Session, edit.Session );
        }
    }

    [Fact]
    public void APanFollowsThePointerWithoutANewValue( )
    {
        var pan = State( PanAtFirst );

        Assert.Same( pan, pan.After( CanvasGestureEvent.Moved( Second ) ) );
    }

    private static readonly IEditSession Session = new StubSession( );

    private static readonly Point2 First = new( 10, 10 );

    private static readonly Point2 Second = new( 20, 20 );

    private static readonly string[] Events =
    [
        Began, Bound, ReleasedLeft, ReleasedRight, BendFinished, PanBegan, PanEnded, BoardMoveBegan, Moved, SpaceReleased, ViewStopped, Canceled
    ];

    private static readonly Dictionary<string, string[]> Expected = new( )
    {
        [Idle] = [EditUnbound, Idle, Idle, Idle, Idle, PanAtSecond, Idle, BoardAtSecond, Idle, Idle, Idle, Idle],
        [EditUnbound] =
            [EditUnbound, EditLeft, EditUnbound, EditUnbound, Idle, EditUnbound, EditUnbound, EditUnbound, EditUnbound, EditUnbound, EditUnbound, Idle],
        [EditLeft] = [EditLeft, EditLeft, Idle, EditLeft, HeldLeft, EditLeft, EditLeft, EditLeft, EditLeft, EditLeft, EditLeft, Idle],
        [HeldLeft] = [HeldLeft, HeldLeft, Idle, HeldLeft, HeldLeft, HeldLeft, HeldLeft, HeldLeft, HeldLeft, HeldLeft, HeldLeft, Idle],
        [PanAtFirst] = [PanAtFirst, PanAtFirst, PanAtFirst, PanAtFirst, PanAtFirst, PanAtSecond, Idle, PanAtFirst, PanAtSecond, PanAtFirst, Idle, Idle],
        [BoardAtFirst] = [BoardAtFirst, BoardAtFirst, Idle, Idle, BoardAtFirst, BoardAtFirst, BoardAtFirst, BoardAtFirst, BoardAtSecond, Idle, Idle, Idle]
    };

    private static CanvasGesture State( string state ) => state switch
    {
        EditUnbound => CanvasGesture.None.After( CanvasGestureEvent.Began( Session ) ),
        EditLeft => State( EditUnbound )
            .After( CanvasGestureEvent.Bound( MouseButton.Left ) ),
        HeldLeft => State( EditLeft )
            .After( CanvasGestureEvent.BendFinished ),
        PanAtFirst => CanvasGesture.None.After( CanvasGestureEvent.PanBegan( First ) ),
        BoardAtFirst => CanvasGesture.None.After( CanvasGestureEvent.BoardMoveBegan( First ) ),
        _ => CanvasGesture.None
    };

    private static CanvasGestureEvent Event( string change ) => change switch
    {
        Began => CanvasGestureEvent.Began( Session ),
        Bound => CanvasGestureEvent.Bound( MouseButton.Left ),
        ReleasedLeft => CanvasGestureEvent.Released( MouseButton.Left ),
        ReleasedRight => CanvasGestureEvent.Released( MouseButton.Right ),
        BendFinished => CanvasGestureEvent.BendFinished,
        PanBegan => CanvasGestureEvent.PanBegan( Second ),
        PanEnded => CanvasGestureEvent.PanEnded,
        BoardMoveBegan => CanvasGestureEvent.BoardMoveBegan( Second ),
        Moved => CanvasGestureEvent.Moved( Second ),
        SpaceReleased => CanvasGestureEvent.SpaceReleased,
        ViewStopped => CanvasGestureEvent.ViewStopped,
        _ => CanvasGestureEvent.Canceled
    };

    private static string Describe( CanvasGesture gesture ) => gesture switch
    {
        CanvasGesture.Idle => Idle,
        CanvasGesture.Edit { Button: null } => EditUnbound,
        CanvasGesture.Edit { Button: MouseButton.Left } => EditLeft,
        CanvasGesture.Held { Button: MouseButton.Left } => HeldLeft,
        CanvasGesture.Pan pan => pan.Last == First ? PanAtFirst : PanAtSecond,
        CanvasGesture.BoardMove board => board.Last == First ? BoardAtFirst : BoardAtSecond,
        _ => "unexpected"
    };

    private sealed class StubSession : IEditSession
    {
        public PublicationIntent Intent => PublicationIntent.Edit;

        public string Label => "stub";

        public Outcome Update( InputEvent input ) => Outcome.Consumed;

        public EditResult<Scene>? Commit( ) => null;

        public void Cancel( )
        {
        }

        public void Build( DisplayListBuilder builder, LayoutContext layout )
        {
        }
    }

    private const string Idle = "idle";

    private const string EditUnbound = "edit, button not bound";

    private const string EditLeft = "edit held by left";

    private const string HeldLeft = "left held, edit ended";

    private const string PanAtFirst = "pan at first";

    private const string PanAtSecond = "pan at second";

    private const string BoardAtFirst = "board move at first";

    private const string BoardAtSecond = "board move at second";

    private const string Began = "began";

    private const string Bound = "bound left";

    private const string ReleasedLeft = "released left";

    private const string ReleasedRight = "released right";

    private const string BendFinished = "bend finished";

    private const string PanBegan = "pan began";

    private const string PanEnded = "pan ended";

    private const string BoardMoveBegan = "board move began";

    private const string Moved = "moved";

    private const string SpaceReleased = "space released";

    private const string ViewStopped = "view stopped";

    private const string Canceled = "canceled";
}
