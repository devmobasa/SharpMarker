using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every state of a widget surface's gesture against every change. A press starts what it pressed, unless the grip or a slider is held,
/// and a press on a disabled widget ends a press without drawing anything pressed; a move goes on with the grip and an adjustment with
/// the slider; a release or a cancel ends what was held. While a value is typed only typing, a commit, a cancel and a rebuild that lays
/// out no slider for it change it; an entry so lost holds its edit until a cancel gives it back.
/// </summary>
public sealed class WidgetGestureTests
{
    public static TheoryData<string, string, string> Transitions => new( )
    {
        { Idle, Press, PressingB },
        { Idle, PressDisabled, Idle },
        { Idle, GrabGrip, GripAtStart },
        { Idle, GrabSlider, DraggingFresh },
        { Idle, BeginEntry, TypingFresh },
        { Idle, Move, Idle },
        { Idle, Adjust, Idle },
        { Idle, Type, Idle },
        { Idle, Release, Idle },
        { Idle, Finish, Idle },
        { Idle, Cancel, Idle },
        { Idle, Lose, Idle },
        { PressingA, Press, PressingB },
        { PressingA, PressDisabled, Idle },
        { PressingA, GrabGrip, GripAtStart },
        { PressingA, GrabSlider, DraggingFresh },
        { PressingA, BeginEntry, TypingFresh },
        { PressingA, Move, PressingA },
        { PressingA, Adjust, PressingA },
        { PressingA, Type, PressingA },
        { PressingA, Release, Idle },
        { PressingA, Finish, PressingA },
        { PressingA, Cancel, Idle },
        { PressingA, Lose, PressingA },
        { GripMoved, Press, GripMoved },
        { GripMoved, PressDisabled, GripMoved },
        { GripMoved, GrabGrip, GripMoved },
        { GripMoved, GrabSlider, GripMoved },
        { GripMoved, BeginEntry, GripMoved },
        { GripMoved, Move, GripMovedAgain },
        { GripMoved, Adjust, GripMoved },
        { GripMoved, Type, GripMoved },
        { GripMoved, Release, Idle },
        { GripMoved, Finish, GripMoved },
        { GripMoved, Cancel, Idle },
        { GripMoved, Lose, GripMoved },
        { Dragging, Press, Dragging },
        { Dragging, PressDisabled, Dragging },
        { Dragging, GrabGrip, Dragging },
        { Dragging, GrabSlider, Dragging },
        { Dragging, BeginEntry, Dragging },
        { Dragging, Move, Dragging },
        { Dragging, Adjust, DraggingOn },
        { Dragging, Type, Dragging },
        { Dragging, Release, Idle },
        { Dragging, Finish, Dragging },
        { Dragging, Cancel, Idle },
        { Dragging, Lose, Dragging },
        { Typing, Press, Typing },
        { Typing, PressDisabled, Typing },
        { Typing, GrabGrip, Typing },
        { Typing, GrabSlider, Typing },
        { Typing, BeginEntry, Typing },
        { Typing, Move, Typing },
        { Typing, Adjust, Typing },
        { Typing, Type, TypingMore },
        { Typing, Release, Typing },
        { Typing, Finish, Idle },
        { Typing, Cancel, Idle },
        { Typing, Lose, Lost },
        { Lost, Press, Lost },
        { Lost, PressDisabled, Lost },
        { Lost, GrabGrip, Lost },
        { Lost, GrabSlider, Lost },
        { Lost, BeginEntry, Lost },
        { Lost, Move, Lost },
        { Lost, Adjust, Lost },
        { Lost, Type, Lost },
        { Lost, Release, Lost },
        { Lost, Finish, Lost },
        { Lost, Cancel, Idle },
        { Lost, Lose, Lost }
    };

    [Theory]
    [MemberData( nameof( Transitions ) )]
    public void EachStateAnswersEachChangeAsTheTableSays( string state, string change, string expected )
    {
        var after = State( state )
            .After( Event( change ) );

        Assert.Equal( Describe( State( expected ) ), Describe( after ) );
    }

    [Fact]
    public void TheTableNamesEveryStateAgainstEveryChangeOnce( )
    {
        var pairs = Transitions
            .Select( row => (row.Data.Item1, row.Data.Item2) )
            .ToArray( );

        Assert.Equal( 6 * Enum.GetValues<WidgetGestureChange>( ).Length, pairs.Distinct( ).Count( ) );
        Assert.Equal( pairs.Length, pairs.Distinct( ).Count( ) );
    }

    private const string Idle = "idle";

    private const string PressingA = "pressing a";

    private const string PressingB = "pressing b";

    private const string GripAtStart = "grip from its start";

    private const string GripMoved = "grip moved";

    private const string GripMovedAgain = "grip moved again";

    private const string Dragging = "dragging at a quarter";

    private const string DraggingOn = "dragging at three quarters";

    private const string DraggingFresh = "dragging the other slider";

    private const string Typing = "typing 12";

    private const string TypingMore = "typing 123";

    private const string TypingFresh = "typing into the other slider";

    private const string Lost = "an entry that lost its slider";

    private const string Press = "press b";

    private const string PressDisabled = "press a disabled widget";

    private const string GrabGrip = "grab the grip";

    private const string GrabSlider = "grab the other slider";

    private const string BeginEntry = "type into the other slider";

    private const string Move = "move";

    private const string Adjust = "adjust";

    private const string Type = "type";

    private const string Release = "release";

    private const string Finish = "finish";

    private const string Cancel = "cancel";

    private const string Lose = "lose the typed slider";

    private static readonly Slider Width = new( "width", "width", 6, 1, 50 );

    private static readonly Slider Opacity = new( "opacity", "opacity", 1, 0, 1 );

    private static readonly ToolbarConfig Toolbar = new( );

    private static readonly Rect2 Bounds = new( 10, 10, 210, 50 );

    private static readonly IPropertyEdit Edit = new NoEdit( );

    private static WidgetGesture State( string name ) => name switch
    {
        Idle => WidgetGesture.Idle,
        PressingA => new PressingWidget( "a", rebind: false ),
        PressingB => new PressingWidget( "b", rebind: false ),
        GripAtStart => new MovingGrip( new( 20, 20 ), Toolbar, Bounds ),
        GripMoved => new MovingGrip( new( 30, 25 ), Toolbar, Bounds ),
        GripMovedAgain => new MovingGrip( new( 40, 30 ), Toolbar, Bounds ),
        Dragging => new DraggingSlider( Width, Edit, 2 ).AdjustTo( 0.25f ),
        DraggingOn => new DraggingSlider( Width, Edit, 2 ).AdjustTo( 0.75f ),
        DraggingFresh => new DraggingSlider( Opacity, Edit, 3 ),
        Typing => new TypingValue( Width, Edit ).Type( "12" ),
        TypingMore => new TypingValue( Width, Edit ).Type( "123" ),
        Lost => new LostEntry( Edit ),
        _ => new TypingValue( Opacity, Edit )
    };

    private static WidgetGestureEvent Event( string name ) => name switch
    {
        Press => WidgetGestureEvent.Pressed( "b" ),
        PressDisabled => WidgetGestureEvent.PressedDisabled,
        GrabGrip => WidgetGestureEvent.GrabbedGrip( new( 20, 20 ), Toolbar, Bounds ),
        GrabSlider => WidgetGestureEvent.GrabbedSlider( Opacity, Edit, 3 ),
        BeginEntry => WidgetGestureEvent.BeganEntry( Opacity, Edit ),
        Move => WidgetGestureEvent.Moved( new( 40, 30 ) ),
        Adjust => WidgetGestureEvent.Adjusted( 0.75f ),
        Type => WidgetGestureEvent.Typed( "123" ),
        Release => WidgetGestureEvent.Released,
        Finish => WidgetGestureEvent.Finished,
        Cancel => WidgetGestureEvent.Canceled,
        _ => WidgetGestureEvent.SliderLost
    };

    /// <summary>What a gesture holds, as text: its states are classes, which compare by identity.</summary>
    private static string Describe( WidgetGesture gesture ) => gesture switch
    {
        PressingWidget pressing => $"pressing {pressing.Widget}, rebind {pressing.Rebind}",
        MovingGrip grip => $"grip at {grip.Last} from {grip.StartBounds}, {ReferenceEquals( grip.Start, Toolbar )}",
        DraggingSlider drag => $"dragging {drag.Dragged.Id} at {drag.Raw}, offset {drag.KnobOffset}, {ReferenceEquals( drag.Edit, Edit )}",
        TypingValue typing => $"typing {typing.Buffer} into {typing.Typed.Id} from {typing.Raw}, {ReferenceEquals( typing.Edit, Edit )}",
        LostEntry lost => $"lost, {ReferenceEquals( lost.Edit, Edit )}",
        _ => ReferenceEquals( gesture, WidgetGesture.Idle ) ? "idle" : gesture.GetType( ).Name
    };

    private sealed class NoEdit : IPropertyEdit
    {
        public bool Preview( string id, PropertyValue value ) => true;

        public Outcome Commit( ) => Outcome.Consumed;

        public void Cancel( )
        {
        }
    }
}
