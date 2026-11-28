namespace SharpMarker.WindowsProof.Tests;

public sealed class HotkeyPhaseTests
{
    private static readonly HotkeyPhase Idle = new HotkeyPhase.Idle( 1 );

    private static readonly HotkeyPhase Watching = new HotkeyPhase.Watching( 1 );

    private static readonly HotkeyPhase Retired = new HotkeyPhase.Retired( );

    // state, event, next state, posts
    private static readonly (string State, string Change, string Next, string Posts)[] Rows =
    [
        ("Idle", "Pressed down", "Watching 2", "ReleasePress"),
        ("Idle", "Pressed up", "Idle 1", "ReleasePressRelease"),
        ("Idle", "Polled 1 up", "Idle 1", "None"),
        ("Idle", "Polled 1 down", "Idle 1", "None"),
        ("Idle", "Polled 2 up", "Idle 1", "None"),
        ("Idle", "LifecycleReset", "Idle 1", "None"),
        ("Idle", "Retired", "Retired", "None"),
        ("Watching", "Pressed down", "Watching 2", "ReleasePress"),
        ("Watching", "Pressed up", "Idle 1", "ReleasePressRelease"),
        ("Watching", "Polled 1 up", "Idle 1", "Release"),
        ("Watching", "Polled 1 down", "Watching 1", "None"),
        ("Watching", "Polled 2 up", "Watching 1", "None"),
        ("Watching", "LifecycleReset", "Idle 1", "None"),
        ("Watching", "Retired", "Retired", "None"),
        ("Retired", "Pressed down", "Retired", "None"),
        ("Retired", "Pressed up", "Retired", "None"),
        ("Retired", "Polled 1 up", "Retired", "None"),
        ("Retired", "Polled 1 down", "Retired", "None"),
        ("Retired", "Polled 2 up", "Retired", "None"),
        ("Retired", "LifecycleReset", "Retired", "None"),
        ("Retired", "Retired", "Retired", "None")
    ];

    public static IEnumerable<object[]> Table => Rows.Select( row => new object[] { row.State, row.Change, row.Next, row.Posts } );

    [Theory]
    [MemberData( nameof( Table ) )]
    public void EachEventLeadsFromEachStateWhereTheTableSays( string state, string change, string next, string posts )
    {
        var (after, delivered) = HotkeyPhase.After( State( state ), Change( change ) );

        Assert.Equal( next, Describe( after ) );
        Assert.Equal( posts, delivered.ToString( ) );
    }

    [Fact]
    public void TheTableCoversEveryStateAgainstEveryEvent( )
    {
        var rows = Rows.Select( row => (row.State, row.Change) ).ToHashSet( );

        Assert.Equal( 3 * 7, rows.Count );
    }

    [Fact]
    public void AReleaseAndAFreshPressBetweenTwoPollsEndTheOldHoldBeforeTheNewOne( )
    {
        var (held, _) = HotkeyPhase.After( Idle, new HotkeyChange.Pressed( true ) );
        var (again, posts) = HotkeyPhase.After( held, new HotkeyChange.Pressed( true ) );
        var (stale, late) = HotkeyPhase.After( again, new HotkeyChange.Polled( 2, false ) );

        Assert.Equal( HotkeyPosts.ReleasePress, posts );
        Assert.Equal( new HotkeyPhase.Watching( 3 ), again );
        Assert.Equal( again, stale );
        Assert.Equal( HotkeyPosts.None, late );
    }

    private static HotkeyPhase State( string name ) => name switch
    {
        "Idle" => Idle,
        "Watching" => Watching,
        _ => Retired
    };

    private static HotkeyChange Change( string name ) => name switch
    {
        "Pressed down" => new HotkeyChange.Pressed( true ),
        "Pressed up" => new HotkeyChange.Pressed( false ),
        "Polled 1 up" => new HotkeyChange.Polled( 1, false ),
        "Polled 1 down" => new HotkeyChange.Polled( 1, true ),
        "Polled 2 up" => new HotkeyChange.Polled( 2, false ),
        "LifecycleReset" => new HotkeyChange.LifecycleReset( ),
        _ => new HotkeyChange.Retired( )
    };

    private static string Describe( HotkeyPhase phase ) => phase switch
    {
        HotkeyPhase.Idle idle => "Idle " + idle.Generation,
        HotkeyPhase.Watching watching => "Watching " + watching.Generation,
        _ => "Retired"
    };
}
