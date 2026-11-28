namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every state of an operation's identity against every event. A cancel request and a hide each add to what the identity is, and neither
/// takes the other away; a completion, a cancel and an expiry retire it whatever it is; a retired identity stays retired.
/// </summary>
public sealed class OperationEntryStateTests
{
    public static TheoryData<string, string, string> Transitions => new( )
    {
        { Live, RequestCancel, CancelRequested },
        { Live, Hide, Hidden },
        { Live, Complete, Retired },
        { Live, Cancel, Retired },
        { Live, Expire, Retired },
        { CancelRequested, RequestCancel, CancelRequested },
        { CancelRequested, Hide, HiddenCancelRequested },
        { CancelRequested, Complete, Retired },
        { CancelRequested, Cancel, Retired },
        { CancelRequested, Expire, Retired },
        { Hidden, RequestCancel, HiddenCancelRequested },
        { Hidden, Hide, Hidden },
        { Hidden, Complete, Retired },
        { Hidden, Cancel, Retired },
        { Hidden, Expire, Retired },
        { HiddenCancelRequested, RequestCancel, HiddenCancelRequested },
        { HiddenCancelRequested, Hide, HiddenCancelRequested },
        { HiddenCancelRequested, Complete, Retired },
        { HiddenCancelRequested, Cancel, Retired },
        { HiddenCancelRequested, Expire, Retired },
        { Retired, RequestCancel, Retired },
        { Retired, Hide, Retired },
        { Retired, Complete, Retired },
        { Retired, Cancel, Retired },
        { Retired, Expire, Retired }
    };

    [Theory]
    [MemberData( nameof( Transitions ) )]
    public void EachStateAnswersEachEventAsTheTableSays( string state, string change, string expected )
    {
        var after = Enum
            .Parse<OperationEntryState>( state )
            .After( Enum.Parse<OperationEntryEvent>( change ) );

        Assert.Equal( Enum.Parse<OperationEntryState>( expected ), after );
    }

    [Fact]
    public void TheTableNamesEveryStateAgainstEveryEventOnce( )
    {
        var pairs = Transitions
            .Select( row => (row.Data.Item1, row.Data.Item2) )
            .ToArray( );

        Assert.Equal( Enum.GetValues<OperationEntryState>( ).Length * Enum.GetValues<OperationEntryEvent>( ).Length, pairs.Distinct( ).Count( ) );
        Assert.Equal( pairs.Length, pairs.Distinct( ).Count( ) );
    }

    private const string Live = nameof( OperationEntryState.Live );

    private const string CancelRequested = nameof( OperationEntryState.CancelRequested );

    private const string Hidden = nameof( OperationEntryState.Hidden );

    private const string HiddenCancelRequested = nameof( OperationEntryState.HiddenCancelRequested );

    private const string Retired = nameof( OperationEntryState.Retired );

    private const string RequestCancel = nameof( OperationEntryEvent.RequestCancel );

    private const string Hide = nameof( OperationEntryEvent.Hide );

    private const string Complete = nameof( OperationEntryEvent.Complete );

    private const string Cancel = nameof( OperationEntryEvent.Cancel );

    private const string Expire = nameof( OperationEntryEvent.Expire );
}
