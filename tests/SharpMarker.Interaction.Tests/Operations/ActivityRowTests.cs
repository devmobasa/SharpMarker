namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every state of an activity row against every change. A running row ends, and a cancelled one stays cancelled whatever ends its
/// worker's stop; a refused publication fails a row its completion finished, and a document waiting for publication runs it again;
/// every other pair leaves the row as it is.
/// </summary>
public sealed class ActivityRowTests
{
    public static TheoryData<string, string, string> Transitions => new( )
    {
        { Running, Done, Done },
        { Running, Failed, Failed },
        { Running, Cancelled, Cancelled },
        { Running, Refused, Ignored },
        { Running, Awaiting, Ignored },
        { Done, Done, Ignored },
        { Done, Failed, Ignored },
        { Done, Cancelled, Ignored },
        { Done, Refused, Failed },
        { Done, Awaiting, Running },
        { Failed, Done, Ignored },
        { Failed, Failed, Ignored },
        { Failed, Cancelled, Ignored },
        { Failed, Refused, Failed },
        { Failed, Awaiting, Ignored },
        { Cancelled, Done, Ignored },
        { Cancelled, Failed, Ignored },
        { Cancelled, Cancelled, Ignored },
        { Cancelled, Refused, Ignored },
        { Cancelled, Awaiting, Ignored }
    };

    [Theory]
    [MemberData( nameof( Transitions ) )]
    public void EachStateAnswersEachChangeAsTheTableSays( string state, string change, string expected )
    {
        var after = Enum
            .Parse<ActivityState>( state )
            .After( Enum.Parse<ActivityChange>( change ) );

        Assert.Equal( expected == Ignored ? null : Enum.Parse<ActivityState>( expected ), after );
    }

    [Fact]
    public void TheTableNamesEveryStateAgainstEveryChangeOnce( )
    {
        var pairs = Transitions
            .Select( row => (row.Data.Item1, row.Data.Item2) )
            .ToArray( );

        Assert.Equal( Enum.GetValues<ActivityState>( ).Length * Enum.GetValues<ActivityChange>( ).Length, pairs.Distinct( ).Count( ) );
        Assert.Equal( pairs.Length, pairs.Distinct( ).Count( ) );
    }

    private const string Ignored = "ignored";

    private const string Running = nameof( ActivityState.Running );

    private const string Done = nameof( ActivityState.Done );

    private const string Failed = nameof( ActivityState.Failed );

    private const string Cancelled = nameof( ActivityState.Cancelled );

    private const string Refused = nameof( ActivityChange.PublicationRefused );

    private const string Awaiting = nameof( ActivityChange.AwaitingPublication );
}
