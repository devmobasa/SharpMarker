using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every state of a palette step's preview against every change. A state reads "shown | pending": a row or "-", then the pending row, who
/// scheduled it and when it applies. A focus on nothing or on the row shown ends what is pending, a focus on the pending row keeps it as
/// it was scheduled, and any other focus schedules it or shows it at once; a tick at its moment shows it; the pointer leaving ends only
/// what the pointer or the wheel scheduled; a held thumbnail shows without applying; a clear leaves nothing.
/// </summary>
public sealed class StepPreviewTests
{
    public static TheoryData<string, string, string, string> Transitions => new( )
    {
        { Nothing, FocusNothing, Nothing, None },
        { Nothing, FocusShown, "- | A pointer 200", None },
        { Nothing, FocusPending, "- | B pointer 200", None },
        { Nothing, KeyNow, "C | -", "C" },
        { Nothing, KeyLater, "- | C key 200", None },
        { Nothing, PointerOn, "- | C pointer 200", None },
        { Nothing, WheelOn, "- | C wheel 200", None },
        { Nothing, Early, Nothing, None },
        { Nothing, Due, Nothing, None },
        { Nothing, Away, Nothing, None },
        { Nothing, Hold, "C | -", None },
        { Nothing, Clear, Nothing, None },
        { Shown, FocusNothing, Shown, None },
        { Shown, FocusShown, Shown, None },
        { Shown, FocusPending, "A | B pointer 200", None },
        { Shown, KeyNow, "C | -", "C" },
        { Shown, KeyLater, "A | C key 200", None },
        { Shown, PointerOn, "A | C pointer 200", None },
        { Shown, WheelOn, "A | C wheel 200", None },
        { Shown, Early, Shown, None },
        { Shown, Due, Shown, None },
        { Shown, Away, Shown, None },
        { Shown, Hold, "C | -", None },
        { Shown, Clear, Nothing, None },
        { KeyPending, FocusNothing, Nothing, None },
        { KeyPending, FocusShown, "- | A pointer 200", None },
        { KeyPending, FocusPending, KeyPending, None },
        { KeyPending, KeyNow, "C | -", "C" },
        { KeyPending, KeyLater, "- | C key 200", None },
        { KeyPending, PointerOn, "- | C pointer 200", None },
        { KeyPending, WheelOn, "- | C wheel 200", None },
        { KeyPending, Early, KeyPending, None },
        { KeyPending, Due, "B | -", "B" },
        { KeyPending, Away, KeyPending, None },
        { KeyPending, Hold, "C | B key 100", None },
        { KeyPending, Clear, Nothing, None },
        { PointerPending, FocusNothing, Shown, None },
        { PointerPending, FocusShown, Shown, None },
        { PointerPending, FocusPending, PointerPending, None },
        { PointerPending, KeyNow, "C | -", "C" },
        { PointerPending, KeyLater, "A | C key 200", None },
        { PointerPending, PointerOn, "A | C pointer 200", None },
        { PointerPending, WheelOn, "A | C wheel 200", None },
        { PointerPending, Early, PointerPending, None },
        { PointerPending, Due, "B | -", "B" },
        { PointerPending, Away, Shown, None },
        { PointerPending, Hold, "C | B pointer 100", None },
        { PointerPending, Clear, Nothing, None },
        { WheelPending, FocusNothing, Nothing, None },
        { WheelPending, FocusShown, "- | A pointer 200", None },
        { WheelPending, FocusPending, WheelPending, None },
        { WheelPending, KeyNow, "C | -", "C" },
        { WheelPending, KeyLater, "- | C key 200", None },
        { WheelPending, PointerOn, "- | C pointer 200", None },
        { WheelPending, WheelOn, "- | C wheel 200", None },
        { WheelPending, Early, WheelPending, None },
        { WheelPending, Due, "B | -", "B" },
        { WheelPending, Away, Nothing, None },
        { WheelPending, Hold, "C | B wheel 100", None },
        { WheelPending, Clear, Nothing, None }
    };

    [Theory]
    [MemberData( nameof( Transitions ) )]
    public void EachStateAnswersEachChangeAsTheTableSays( string state, string change, string expected, string applied )
    {
        var (next, shown) = State( state )
            .After( Event( change ) );

        Assert.Equal( State( expected ), next );
        Assert.Equal( Row( applied ), shown );
    }

    [Fact]
    public void TheTableNamesEveryStateAgainstEveryChangeOnce( )
    {
        var pairs = Transitions
            .Select( row => (row.Data.Item1, row.Data.Item2) )
            .ToArray( );

        Assert.Equal( 5 * 12, pairs.Distinct( ).Count( ) );
        Assert.Equal( pairs.Length, pairs.Distinct( ).Count( ) );
    }

    private const string None = "-";

    private const string Nothing = "- | -";

    private const string Shown = "A | -";

    private const string KeyPending = "- | B key 100";

    private const string PointerPending = "A | B pointer 100";

    private const string WheelPending = "- | B wheel 100";

    private const string FocusNothing = "focus -";

    private const string FocusShown = "focus A pointer 200";

    private const string FocusPending = "focus B pointer 200";

    private const string KeyNow = "focus C key now";

    private const string KeyLater = "focus C key 200";

    private const string PointerOn = "focus C pointer 200";

    private const string WheelOn = "focus C wheel 200";

    private const string Early = "tick 99";

    private const string Due = "tick 100";

    private const string Away = "away";

    private const string Hold = "hold C";

    private const string Clear = "clear";

    private static readonly Dictionary<string, PaletteResult> Rows = new( )
    {
        ["A"] = new( PaletteKind.Fonts, "A", PaletteCommandNames.Font ),
        ["B"] = new( PaletteKind.Fonts, "B", PaletteCommandNames.Font ),
        ["C"] = new( PaletteKind.Fonts, "C", PaletteCommandNames.Font )
    };

    private static PaletteResult? Row( string name ) => name == None ? null : Rows[name];

    private static StepPreview State( string text )
    {
        var parts = text.Split( " | " );

        return new( Row( parts[0] ), Pending( parts[1] ) );
    }

    private static PendingPreview? Pending( string text )
    {
        if ( text == None )
        {
            return null;
        }

        var words = text.Split( ' ' );

        return new( Rows[words[0]], long.Parse( words[2], CultureInfo.InvariantCulture ), Source( words[1] ) );
    }

    private static PreviewSource Source( string word ) => Enum.Parse<PreviewSource>( word, ignoreCase: true );

    private static StepPreviewEvent Event( string text )
    {
        var words = text.Split( ' ' );

        return words[0] switch
        {
            "focus" when words.Length == 2 => StepPreviewEvent.Focused( Row( words[1] ), PreviewSource.Key, null ),
            "focus" when words[3] == "now" => StepPreviewEvent.Focused( Row( words[1] ), Source( words[2] ), null ),
            "focus" => StepPreviewEvent.Focused( Row( words[1] ), Source( words[2] ), long.Parse( words[3], CultureInfo.InvariantCulture ) ),
            "tick" => StepPreviewEvent.Ticked( long.Parse( words[1], CultureInfo.InvariantCulture ) ),
            "away" => StepPreviewEvent.PointerAway,
            "hold" => StepPreviewEvent.Held( Rows[words[1]] ),
            _ => StepPreviewEvent.Cleared
        };
    }
}
