using SharpMarker.App;
using SharpMarker.Domain;

namespace SharpMarker.App.Tests;

/// <summary>
/// Every change of every background decode state, against a table: a paint makes an image pending, a busy codec defers and keeps it
/// pending, a failure shows it missing until another is painted, a hide keeps only a retry's time, and a late change for an image no longer
/// wanted changes nothing.
/// </summary>
public sealed class BackgroundDecodeStateTests
{
    private const long Due = 10;

    private const long Later = 20;

    private static readonly AssetId First = new( new string( 'a', 64 ) );

    private static readonly AssetId Second = new( new string( 'b', 64 ) );

    private static readonly Dictionary<string, BackgroundDecode> States = new( )
    {
        ["none"] = BackgroundDecode.None.Now,
        ["wanted"] = BackgroundDecode.Wanted.Now,
        ["in flight"] = new BackgroundDecode.InFlight( First ),
        ["deferred"] = new BackgroundDecode.Deferred( First, Due, true ),
        ["deferred, hidden"] = new BackgroundDecode.Deferred( First, Due, false ),
        ["ready"] = new BackgroundDecode.Ready( First ),
        ["failed"] = new BackgroundDecode.Failed( First )
    };

    private static readonly Dictionary<string, BackgroundChange> Changes = new( )
    {
        ["painted"] = new( BackgroundStep.Painted, First ),
        ["painted another"] = new( BackgroundStep.Painted, Second ),
        ["retry dropped, another wanted"] = new( BackgroundStep.RetryDropped, Second ),
        ["retry dropped, none wanted"] = new( BackgroundStep.RetryDropped ),
        ["requested another"] = new( BackgroundStep.Requested, Second ),
        ["requested none"] = new( BackgroundStep.Requested ),
        ["deferred"] = new( BackgroundStep.Deferred, First, Later ),
        ["another deferred"] = new( BackgroundStep.Deferred, Second, Later ),
        ["failed"] = new( BackgroundStep.Failed ),
        ["installed another"] = new( BackgroundStep.Installed, Second ),
        ["unreadable"] = new( BackgroundStep.Unreadable, First ),
        ["another unreadable"] = new( BackgroundStep.Unreadable, Second ),
        ["asset arrived"] = new( BackgroundStep.AssetArrived, First ),
        ["hidden"] = new( BackgroundStep.Hidden )
    };

    private static readonly BackgroundDecode None = BackgroundDecode.None.Now;

    private static readonly BackgroundDecode Wanted = BackgroundDecode.Wanted.Now;

    private static readonly BackgroundDecode Requested = new BackgroundDecode.InFlight( Second );

    private static readonly BackgroundDecode Installed = new BackgroundDecode.Ready( Second );

    private static readonly BackgroundDecode Retrying = new BackgroundDecode.Deferred( First, Later, true );

    private static readonly Dictionary<(string State, string Change), BackgroundDecode> Table = new( )
    {
        [("none", "painted")] = Wanted,
        [("none", "painted another")] = Wanted,
        [("none", "retry dropped, another wanted")] = None,
        [("none", "retry dropped, none wanted")] = None,
        [("none", "requested another")] = Requested,
        [("none", "requested none")] = None,
        [("none", "deferred")] = None,
        [("none", "another deferred")] = None,
        [("none", "failed")] = None,
        [("none", "installed another")] = Installed,
        [("none", "unreadable")] = None,
        [("none", "another unreadable")] = None,
        [("none", "asset arrived")] = None,
        [("none", "hidden")] = None,

        [("wanted", "painted")] = Wanted,
        [("wanted", "painted another")] = Wanted,
        [("wanted", "retry dropped, another wanted")] = Wanted,
        [("wanted", "retry dropped, none wanted")] = Wanted,
        [("wanted", "requested another")] = Requested,
        [("wanted", "requested none")] = None,
        [("wanted", "deferred")] = Wanted,
        [("wanted", "another deferred")] = Wanted,
        [("wanted", "failed")] = None,
        [("wanted", "installed another")] = Installed,
        [("wanted", "unreadable")] = Wanted,
        [("wanted", "another unreadable")] = Wanted,
        [("wanted", "asset arrived")] = Wanted,
        [("wanted", "hidden")] = None,

        [("in flight", "painted")] = new BackgroundDecode.InFlight( First ),
        [("in flight", "painted another")] = Wanted,
        [("in flight", "retry dropped, another wanted")] = new BackgroundDecode.InFlight( First ),
        [("in flight", "retry dropped, none wanted")] = new BackgroundDecode.InFlight( First ),
        [("in flight", "requested another")] = Requested,
        [("in flight", "requested none")] = None,
        [("in flight", "deferred")] = Retrying,
        [("in flight", "another deferred")] = new BackgroundDecode.InFlight( First ),
        [("in flight", "failed")] = new BackgroundDecode.Failed( First ),
        [("in flight", "installed another")] = Installed,
        [("in flight", "unreadable")] = new BackgroundDecode.Failed( First ),
        [("in flight", "another unreadable")] = new BackgroundDecode.InFlight( First ),
        [("in flight", "asset arrived")] = Wanted,
        [("in flight", "hidden")] = None,

        [("deferred", "painted")] = new BackgroundDecode.Deferred( First, Due, true ),
        [("deferred", "painted another")] = new BackgroundDecode.Deferred( First, Due, true ),
        [("deferred", "retry dropped, another wanted")] = Wanted,
        [("deferred", "retry dropped, none wanted")] = None,
        [("deferred", "requested another")] = Requested,
        [("deferred", "requested none")] = None,
        [("deferred", "deferred")] = new BackgroundDecode.Deferred( First, Due, true ),
        [("deferred", "another deferred")] = new BackgroundDecode.Deferred( First, Due, true ),
        [("deferred", "failed")] = new BackgroundDecode.Deferred( First, Due, false ),
        [("deferred", "installed another")] = Installed,
        [("deferred", "unreadable")] = new BackgroundDecode.Deferred( First, Due, true ),
        [("deferred", "another unreadable")] = new BackgroundDecode.Deferred( First, Due, true ),
        [("deferred", "asset arrived")] = new BackgroundDecode.Deferred( First, Due, true ),
        [("deferred", "hidden")] = new BackgroundDecode.Deferred( First, Due, false ),

        [("deferred, hidden", "painted")] = new BackgroundDecode.Deferred( First, Due, true ),
        [("deferred, hidden", "painted another")] = new BackgroundDecode.Deferred( First, Due, true ),
        [("deferred, hidden", "retry dropped, another wanted")] = Wanted,
        [("deferred, hidden", "retry dropped, none wanted")] = None,
        [("deferred, hidden", "requested another")] = Requested,
        [("deferred, hidden", "requested none")] = None,
        [("deferred, hidden", "deferred")] = new BackgroundDecode.Deferred( First, Due, false ),
        [("deferred, hidden", "another deferred")] = new BackgroundDecode.Deferred( First, Due, false ),
        [("deferred, hidden", "failed")] = new BackgroundDecode.Deferred( First, Due, false ),
        [("deferred, hidden", "installed another")] = Installed,
        [("deferred, hidden", "unreadable")] = new BackgroundDecode.Deferred( First, Due, false ),
        [("deferred, hidden", "another unreadable")] = new BackgroundDecode.Deferred( First, Due, false ),
        [("deferred, hidden", "asset arrived")] = new BackgroundDecode.Deferred( First, Due, false ),
        [("deferred, hidden", "hidden")] = new BackgroundDecode.Deferred( First, Due, false ),

        [("ready", "painted")] = Wanted,
        [("ready", "painted another")] = Wanted,
        [("ready", "retry dropped, another wanted")] = new BackgroundDecode.Ready( First ),
        [("ready", "retry dropped, none wanted")] = new BackgroundDecode.Ready( First ),
        [("ready", "requested another")] = Requested,
        [("ready", "requested none")] = None,
        [("ready", "deferred")] = Retrying,
        [("ready", "another deferred")] = new BackgroundDecode.Ready( First ),
        [("ready", "failed")] = new BackgroundDecode.Ready( First ),
        [("ready", "installed another")] = Installed,
        [("ready", "unreadable")] = new BackgroundDecode.Failed( First ),
        [("ready", "another unreadable")] = new BackgroundDecode.Ready( First ),
        [("ready", "asset arrived")] = new BackgroundDecode.Ready( First ),
        [("ready", "hidden")] = None,

        [("failed", "painted")] = new BackgroundDecode.Failed( First ),
        [("failed", "painted another")] = Wanted,
        [("failed", "retry dropped, another wanted")] = new BackgroundDecode.Failed( First ),
        [("failed", "retry dropped, none wanted")] = new BackgroundDecode.Failed( First ),
        [("failed", "requested another")] = Requested,
        [("failed", "requested none")] = None,
        [("failed", "deferred")] = Retrying,
        [("failed", "another deferred")] = new BackgroundDecode.Failed( First ),
        [("failed", "failed")] = new BackgroundDecode.Failed( First ),
        [("failed", "installed another")] = Installed,
        [("failed", "unreadable")] = new BackgroundDecode.Failed( First ),
        [("failed", "another unreadable")] = new BackgroundDecode.Failed( First ),
        [("failed", "asset arrived")] = None,
        [("failed", "hidden")] = None
    };

    public static IEnumerable<object[]> Pairs( ) =>
        from state in States.Keys
        from change in Changes.Keys
        select new object[] { state, change };

    [Theory]
    [MemberData( nameof( Pairs ) )]
    public void EveryChangeOfEveryStateLeadsWhereTheTableSays( string state, string change ) =>
        Assert.Equal( Table[(state, change)], States[state].After( Changes[change] ) );

    [Fact]
    public void TheTableListsEveryPairOnce( ) => Assert.Equal( States.Count * Changes.Count, Table.Count );

    /// <summary>
    /// A change a state does not name is a completion for an image no longer wanted. It arrives on the owner thread, where a throw ends a
    /// hidden daemon, so it leaves the decode as it is.
    /// </summary>
    [Fact]
    public void ALateChangeForAnImageNoLongerWantedLeavesTheDecodeAsItIs( )
    {
        var waiting = new BackgroundDecode.Deferred( First, Due, true );

        Assert.Same( waiting, waiting.After( new( BackgroundStep.Unreadable, Second ) ) );
        Assert.Same( None, None.After( new( BackgroundStep.AssetArrived, First ) ) );
        Assert.Same( Wanted, Wanted.After( new( BackgroundStep.RetryDropped ) ) );
    }

    [Fact]
    public void OnlyWantedAnInFlightAndAWaitingRetryArePending( )
    {
        Assert.Equal( ["wanted", "in flight", "deferred"], States.Where( state => state.Value.Pending ).Select( state => state.Key ) );
        Assert.Equal( ["in flight", "ready", "failed"], States.Where( state => state.Value.Requested == First ).Select( state => state.Key ) );
    }
}
