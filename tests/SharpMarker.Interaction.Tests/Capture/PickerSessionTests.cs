using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every state of the region picker's session against every event: an open picker borrows a freeze until one it caused is claimed, a blur
/// published on that freeze takes it back to borrowing, a new opening starts afresh, and leaving closes it whatever it held.
/// </summary>
public sealed class PickerSessionTests
{
    private static readonly AssetId Caused = new( new string( 'a', 64 ) );

    private static readonly AssetId Later = new( new string( 'b', 64 ) );

    private static readonly RegionPurpose Text = new TextPurpose( );

    private static readonly RegionPurpose Image = new ImageObjectPurpose( );

    public static TheoryData<string, string, string?, string?> Transitions => new( )
    {
        { Closed, Opened, ImageCommand, null },
        { Closed, Claimed, null, null },
        { Closed, Yielded, null, null },
        { Closed, Left, null, null },
        { Borrowing, Opened, ImageCommand, null },
        { Borrowing, Claimed, TextCommand, LaterFreeze },
        { Borrowing, Yielded, TextCommand, null },
        { Borrowing, Left, null, null },
        { Holding, Opened, ImageCommand, null },
        { Holding, Claimed, TextCommand, LaterFreeze },
        { Holding, Yielded, TextCommand, null },
        { Holding, Left, null, null }
    };

    [Theory]
    [MemberData( nameof( Transitions ) )]
    public void EachStateAnswersEachEventAsTheTableSays( string state, string change, string? purpose, string? freeze )
    {
        var after = State( state )
            .After( Event( change ) );

        Assert.Equal( purpose, after.Purpose?.Command );
        Assert.Equal( freeze, after.OwnFreeze?.Sha256Hex );
    }

    [Fact]
    public void ABorrowingPickerHoldsNoFreezeAndAHoldingOneHoldsTheFreezeItCaused( )
    {
        Assert.Null( State( Borrowing ).OwnFreeze );
        Assert.Equal( Caused, State( Holding ).OwnFreeze );
        Assert.Equal( TextCommand, State( Holding ).Purpose?.Command );
    }

    private const string Closed = "closed";

    private const string Borrowing = "borrowing";

    private const string Holding = "holding";

    private const string Opened = "opened";

    private const string Claimed = "claimed";

    private const string Yielded = "yielded";

    private const string Left = "left";

    private const string TextCommand = "copy_text_from_screen";

    private const string ImageCommand = "capture_region_object";

    private static readonly string LaterFreeze = new( 'b', 64 );

    private static PickerSession State( string name ) => name switch
    {
        Closed => PickerSession.Closed,
        Borrowing => PickerSession.Closed.After( new PickerEvent.Opened( Text ) ),
        _ => PickerSession
            .Closed.After( new PickerEvent.Opened( Text ) )
            .After( new PickerEvent.FreezeClaimed( Caused ) )
    };

    private static PickerEvent Event( string name ) => name switch
    {
        Opened => new PickerEvent.Opened( Image ),
        Claimed => new PickerEvent.FreezeClaimed( Later ),
        Yielded => PickerEvent.Yielded,
        _ => PickerEvent.Gone
    };
}
