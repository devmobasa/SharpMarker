namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every drag of the text editor against every event: a press starts its drag when none is held, a press while one is held keeps the one
/// that outranks it (wrapping, then moving, then selecting) and a later move restarts from its own press, and an end leaves no drag.
/// </summary>
public sealed class TextDragTests
{
    public static TheoryData<string, string, string> Transitions => new( )
    {
        { None, PressSelect, Selecting },
        { None, PressMove, MovingAgain },
        { None, PressWrap, Wrapping },
        { None, End, None },
        { Selecting, PressSelect, Selecting },
        { Selecting, PressMove, MovingAgain },
        { Selecting, PressWrap, Wrapping },
        { Selecting, End, None },
        { Moving, PressSelect, Moving },
        { Moving, PressMove, MovingAgain },
        { Moving, PressWrap, Wrapping },
        { Moving, End, None },
        { Wrapping, PressSelect, Wrapping },
        { Wrapping, PressMove, Wrapping },
        { Wrapping, PressWrap, Wrapping },
        { Wrapping, End, None }
    };

    [Theory]
    [MemberData( nameof( Transitions ) )]
    public void EachDragAnswersEachEventAsTheTableSays( string drag, string change, string expected )
    {
        var after = Drag( drag )
            .After( Event( change ) );

        Assert.Equal( Drag( expected ), after );
        Assert.Equal( expected != None, after.Held );
    }

    private const string None = "none";

    private const string Selecting = "selecting";

    private const string Moving = "moving from its first press";

    private const string MovingAgain = "moving from a later press";

    private const string Wrapping = "wrapping";

    private const string PressSelect = "press that selects";

    private const string PressMove = "press that moves";

    private const string PressWrap = "press on the wrap handle";

    private const string End = "end";

    private static TextDrag Drag( string name ) => name switch
    {
        None => TextDrag.None,
        Selecting => TextDrag.Selecting,
        Moving => new MovingText( new( 10, 10 ), new( 100, 100 ) ),
        MovingAgain => new MovingText( new( 40, 20 ), new( 120, 110 ) ),
        _ => TextDrag.Wrapping
    };

    private static TextDragEvent Event( string name ) => name switch
    {
        PressSelect => new( TextDrag.Selecting ),
        PressMove => new( Drag( MovingAgain ) ),
        PressWrap => new( TextDrag.Wrapping ),
        _ => TextDragEvent.End
    };
}
