using System.Collections.Immutable;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every mode of the shortcut card against every event: a press and its release on the same chip record a key for it, as Enter does; the
/// wheel or a release elsewhere ends a press; Escape closes the card unless it goes back from a recording to the chips; and a reload that
/// changed the keys a recording started from sends the card back to the chips. Every other pair leaves the mode as it was; none throws.
/// </summary>
public sealed class CaptureModeTests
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
        Assert.Equal( [ReplaceOnly, Choosing, ChipPressed, Recording], Expected.Keys );
        Assert.All( Expected.Values, results => Assert.Equal( Events.Length, results.Length ) );
    }

    [Fact]
    public void ACommandWithTwoKeysStartsOnItsChipsAndOneWithFewerTakesTheKeyAtOnce( )
    {
        Assert.Equal( new CaptureMode.Choosing( null ), CaptureMode.For( Both ) );
        Assert.IsType<CaptureMode.ReplaceOnly>( CaptureMode.For( OnlyF7 ) );
        Assert.IsType<CaptureMode.ReplaceOnly>( CaptureMode.For( [] ) );
    }

    [Fact]
    public void ARecordingReplacesItsChipsKeyOrAddsOneAfterThem( )
    {
        Assert.Equal( new KeyChord( KeyCode.F8, Modifiers.None ), new CaptureMode.RecordingFromChips( 1, Both ).Replacing );
        Assert.Null( new CaptureMode.RecordingFromChips( 2, Both ).Replacing );
    }

    private static readonly ImmutableArray<KeyChord> OnlyF7 = [new( KeyCode.F7, Modifiers.None )];

    private static readonly ImmutableArray<KeyChord> Both = [new( KeyCode.F7, Modifiers.None ), new( KeyCode.F8, Modifiers.None )];

    private static readonly string[] Events =
    [
        PressedChip1, PressedNoChip, ReleasedOverChip1, ReleasedOverChip0, ChoseChip0, Wheel, Escape, ReloadedToF7, ReloadedToBoth
    ];

    private static readonly Dictionary<string, string[]> Expected = new( )
    {
        [ReplaceOnly] =
        [
            ReplacingF7, ReplacingF7, ReplacingF7, ReplacingF7, ReplacingF7, ReplacingF7, ReplacingF7 + Closes, ReplacingF7,
            OnChips + ChoosesAgain
        ],
        [Choosing] = [OnChip1, OnChips, OnChips, OnChips, RecordingChip0, OnChips, OnChips + Closes, OnChips, OnChips],
        [ChipPressed] = [OnChip1, OnChips, RecordingChip1, OnChips, RecordingChip0, OnChips, OnChip1 + Closes, OnChip1, OnChip1],
        [Recording] =
        [
            RecordingForChip1, RecordingForChip1, RecordingForChip1, RecordingForChip1, RecordingForChip1, RecordingForChip1,
            OnChips + ForgetsRefusal, OnChips + ChoosesAgain, RecordingForChip1
        ]
    };

    private static CaptureMode State( string state ) => state switch
    {
        ReplaceOnly => new CaptureMode.ReplaceOnly( OnlyF7 ),
        ChipPressed => new CaptureMode.Choosing( 1 ),
        Recording => new CaptureMode.RecordingFromChips( 1, Both ),
        _ => new CaptureMode.Choosing( null )
    };

    private static CaptureEvent Event( string change ) => change switch
    {
        PressedChip1 => new CaptureEvent.ChipPressed( 1 ),
        PressedNoChip => new CaptureEvent.ChipPressed( null ),
        ReleasedOverChip1 => new CaptureEvent.ChipReleased( 1, Both ),
        ReleasedOverChip0 => new CaptureEvent.ChipReleased( 0, Both ),
        ChoseChip0 => new CaptureEvent.ChipChosen( 0, Both ),
        Wheel => CaptureEvent.Wheel,
        Escape => CaptureEvent.Escape,
        ReloadedToF7 => new CaptureEvent.Reloaded( OnlyF7 ),
        _ => new CaptureEvent.Reloaded( Both )
    };

    private static string Describe( CaptureStep step )
    {
        var mode = step.Next switch
        {
            CaptureMode.ReplaceOnly replacing => "replacing " + Keys( replacing.Recorded ),
            CaptureMode.Choosing { Pressed: { } chip } => "on the chips, chip " + chip + " pressed",
            CaptureMode.Choosing => OnChips,
            CaptureMode.RecordingFromChips recording => "recording for chip " + recording.Chip + " of " + Keys( recording.Recorded ),
            _ => "unexpected"
        };

        var work = step.Work switch
        {
            CaptureWork.Close => Closes,
            CaptureWork.Record => ChipChosen,
            CaptureWork.ForgetRefusal => ForgetsRefusal,
            CaptureWork.ChooseAgain => ChoosesAgain,
            _ => ""
        };

        return mode + work;
    }

    private static string Keys( ImmutableArray<KeyChord> chords ) => string.Join( " ", chords.Select( chord => chord.Key ) );

    private const string ReplaceOnly = "replace only";

    private const string Choosing = "choosing";

    private const string ChipPressed = "choosing with chip 1 pressed";

    private const string Recording = "recording for chip 1";

    private const string ReplacingF7 = "replacing F7";

    private const string OnChips = "on the chips";

    private const string OnChip1 = "on the chips, chip 1 pressed";

    private const string RecordingChip0 = "recording for chip 0 of F7 F8" + ChipChosen;

    private const string RecordingChip1 = "recording for chip 1 of F7 F8" + ChipChosen;

    private const string RecordingForChip1 = "recording for chip 1 of F7 F8";

    private const string Closes = "; closes";

    private const string ChipChosen = "; chip chosen";

    private const string ForgetsRefusal = "; refusal forgotten";

    private const string ChoosesAgain = "; choose again";

    private const string PressedChip1 = "pressed on chip 1";

    private const string PressedNoChip = "pressed on no chip";

    private const string ReleasedOverChip1 = "released over chip 1";

    private const string ReleasedOverChip0 = "released over chip 0";

    private const string ChoseChip0 = "Enter on chip 0";

    private const string Wheel = "wheel";

    private const string Escape = "Escape";

    private const string ReloadedToF7 = "reloaded to F7";

    private const string ReloadedToBoth = "reloaded to F7 and F8";
}
