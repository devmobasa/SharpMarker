using SharpMarker.Interaction.Operations;

namespace SharpMarker.Hosting.Tests;

/// <summary>
/// The session's save lifecycle as a table: every state, with and without a failure, an edit made during a save and a queued explicit save,
/// against every change. A pair the table marks null is one the lifecycle refuses.
/// </summary>
public sealed class SaveStateTests
{
    private const long Now = 30;

    private static readonly WorkerNotice Earlier = new FixedWorkerNotice( WorkerNoticeId.SessionDurabilityWarning );

    private static readonly WorkerNotice Latest = new SessionSaveFailedNotice( null );

    private static readonly SaveFailure Before = new( 1, Earlier );

    private static readonly SaveFailure Waiting = new( 1, Earlier, 1, WaitsForChange: true );

    private static readonly SaveFailure Restarted = new( 1, Earlier, 0 );

    private static readonly SaveFailure Failed = new( Now, Latest );

    private static readonly SaveFailure FailedTwice = new( Now, Latest, 2 );

    private static readonly SaveFailure FailedForGood = new( Now, Latest, 1, WaitsForChange: true );

    private static readonly Dictionary<string, SaveState> States = new( )
    {
        ["clean"] = new SaveState.Clean( 5, null ),
        ["clean, failed"] = new SaveState.Clean( 5, Before ),
        ["dirty"] = new SaveState.Dirty( 10, 20, null ),
        ["dirty, failed"] = new SaveState.Dirty( 10, 20, Before ),
        ["dirty, waiting"] = new SaveState.Dirty( 10, 20, Waiting ),
        ["saving"] = new SaveState.InFlight( 10, 20, null, false, null, Task.CompletedTask ),
        ["saving, restarted"] = new SaveState.InFlight( 10, 20, null, false, null, Task.CompletedTask ) { RetryRestarted = true },
        ["saving, edited"] = new SaveState.InFlight( 10, 20, 25, false, null, Task.CompletedTask ),
        ["saving, explicit queued, failed"] = new SaveState.InFlight( 10, 20, null, true, Before, Task.CompletedTask )
    };

    private static readonly Dictionary<string, SaveEvent> Changes = new( )
    {
        ["edited"] = new SaveEvent.Edited( Now ),
        ["autosave started"] = new SaveEvent.Started( Now, Forced: false, Task.CompletedTask ),
        ["explicit save started"] = new SaveEvent.Started( Now, Forced: true, Task.CompletedTask ),
        ["explicit requested"] = new SaveEvent.ExplicitRequested( ),
        ["completed, covering"] = new SaveEvent.Completed( Now, Covered: true, null ),
        ["completed, partial"] = new SaveEvent.Completed( Now, Covered: false, null ),
        ["completed, failed"] = new SaveEvent.Completed( Now, Covered: false, Latest ),
        ["completed, needs change"] = new SaveEvent.Completed( Now, Covered: false, Latest, NeedsChange: true ),
        ["retry restarted"] = new SaveEvent.RetryRestarted( ),
        ["adopted"] = new SaveEvent.Adopted( )
    };

    private static readonly Dictionary<(string State, string Change), SaveState?> Table = new( )
    {
        [("clean", "edited")] = new SaveState.Dirty( Now, Now, null ),
        [("clean", "autosave started")] = null,
        [("clean", "explicit save started")] = new SaveState.InFlight( Now, 5, null, false, null, Task.CompletedTask ),
        [("clean", "explicit requested")] = null,
        [("clean", "completed, covering")] = new SaveState.Clean( 5, null ),
        [("clean", "completed, partial")] = new SaveState.Clean( 5, null ),
        [("clean", "completed, failed")] = new SaveState.Clean( 5, Failed ),
        [("clean", "completed, needs change")] = new SaveState.Clean( 5, FailedForGood ),
        [("clean", "retry restarted")] = new SaveState.Clean( 5, null ),
        [("clean", "adopted")] = new SaveState.Clean( 5, null ),

        [("clean, failed", "edited")] = new SaveState.Dirty( Now, Now, Before ),
        [("clean, failed", "autosave started")] = null,
        [("clean, failed", "explicit save started")] = new SaveState.InFlight( Now, 5, null, false, Before, Task.CompletedTask ),
        [("clean, failed", "explicit requested")] = null,
        [("clean, failed", "completed, covering")] = new SaveState.Clean( 5, Before ),
        [("clean, failed", "completed, partial")] = new SaveState.Clean( 5, Before ),
        [("clean, failed", "completed, failed")] = new SaveState.Clean( 5, FailedTwice ),
        [("clean, failed", "completed, needs change")] = new SaveState.Clean( 5, FailedForGood ),
        [("clean, failed", "retry restarted")] = new SaveState.Clean( 5, Restarted ),
        [("clean, failed", "adopted")] = new SaveState.Clean( 5, null ),

        [("dirty", "edited")] = new SaveState.Dirty( 10, Now, null ),
        [("dirty", "autosave started")] = new SaveState.InFlight( 10, 20, null, false, null, Task.CompletedTask ),
        [("dirty", "explicit save started")] = new SaveState.InFlight( 10, 20, null, false, null, Task.CompletedTask ),
        [("dirty", "explicit requested")] = null,
        [("dirty", "completed, covering")] = new SaveState.Dirty( 10, 20, null ),
        [("dirty", "completed, partial")] = new SaveState.Dirty( 10, 20, null ),
        [("dirty", "completed, failed")] = new SaveState.Dirty( 10, 20, Failed ),
        [("dirty", "completed, needs change")] = new SaveState.Dirty( 10, 20, FailedForGood ),
        [("dirty", "retry restarted")] = new SaveState.Dirty( 10, 20, null ),
        [("dirty", "adopted")] = new SaveState.Clean( 20, null ),

        [("dirty, failed", "edited")] = new SaveState.Dirty( 10, Now, Before ),
        [("dirty, failed", "autosave started")] = new SaveState.InFlight( 10, 20, null, false, Before, Task.CompletedTask ),
        [("dirty, failed", "explicit save started")] = new SaveState.InFlight( 10, 20, null, false, Before, Task.CompletedTask ),
        [("dirty, failed", "explicit requested")] = null,
        [("dirty, failed", "completed, covering")] = new SaveState.Dirty( 10, 20, Before ),
        [("dirty, failed", "completed, partial")] = new SaveState.Dirty( 10, 20, Before ),
        [("dirty, failed", "completed, failed")] = new SaveState.Dirty( 10, 20, FailedTwice ),
        [("dirty, failed", "completed, needs change")] = new SaveState.Dirty( 10, 20, FailedForGood ),
        [("dirty, failed", "retry restarted")] = new SaveState.Dirty( 10, 20, Restarted ),
        [("dirty, failed", "adopted")] = new SaveState.Clean( 20, null ),

        [("dirty, waiting", "edited")] = new SaveState.Dirty( 10, Now, Before ),
        [("dirty, waiting", "autosave started")] = new SaveState.InFlight( 10, 20, null, false, Waiting, Task.CompletedTask ),
        [("dirty, waiting", "explicit save started")] = new SaveState.InFlight( 10, 20, null, false, Waiting, Task.CompletedTask ),
        [("dirty, waiting", "explicit requested")] = null,
        [("dirty, waiting", "completed, covering")] = new SaveState.Dirty( 10, 20, Waiting ),
        [("dirty, waiting", "completed, partial")] = new SaveState.Dirty( 10, 20, Waiting ),
        [("dirty, waiting", "completed, failed")] = new SaveState.Dirty( 10, 20, FailedTwice ),
        [("dirty, waiting", "completed, needs change")] = new SaveState.Dirty( 10, 20, FailedForGood ),
        [("dirty, waiting", "retry restarted")] = new SaveState.Dirty( 10, 20, Restarted ),
        [("dirty, waiting", "adopted")] = new SaveState.Clean( 20, null ),

        [("saving", "edited")] = new SaveState.InFlight( 10, Now, Now, false, null, Task.CompletedTask ),
        [("saving", "autosave started")] = null,
        [("saving", "explicit save started")] = null,
        [("saving", "explicit requested")] = new SaveState.InFlight( 10, 20, null, true, null, Task.CompletedTask ),
        [("saving", "completed, covering")] = new SaveState.Clean( 20, null ),
        [("saving", "completed, partial")] = new SaveState.Dirty( Now, 20, null ),
        [("saving", "completed, failed")] = new SaveState.Dirty( 10, 20, Failed ),
        [("saving", "completed, needs change")] = new SaveState.Dirty( 10, 20, FailedForGood ),
        [("saving", "retry restarted")] = new SaveState.InFlight( 10, 20, null, false, null, Task.CompletedTask ) { RetryRestarted = true },
        [("saving", "adopted")] = null,

        [("saving, restarted", "edited")] = new SaveState.InFlight( 10, Now, Now, false, null, Task.CompletedTask ) { RetryRestarted = true },
        [("saving, restarted", "autosave started")] = null,
        [("saving, restarted", "explicit save started")] = null,
        [("saving, restarted", "explicit requested")] = new SaveState.InFlight( 10, 20, null, true, null, Task.CompletedTask ) { RetryRestarted = true },
        [("saving, restarted", "completed, covering")] = new SaveState.Clean( 20, null ),
        [("saving, restarted", "completed, partial")] = new SaveState.Dirty( Now, 20, null ),
        [("saving, restarted", "completed, failed")] = new SaveState.Dirty( 10, 20, Failed ),
        [("saving, restarted", "completed, needs change")] = new SaveState.Dirty( 10, 20, Failed ),
        [("saving, restarted", "retry restarted")] = new SaveState.InFlight( 10, 20, null, false, null, Task.CompletedTask ) { RetryRestarted = true },
        [("saving, restarted", "adopted")] = null,

        [("saving, edited", "edited")] = new SaveState.InFlight( 10, Now, 25, false, null, Task.CompletedTask ),
        [("saving, edited", "autosave started")] = null,
        [("saving, edited", "explicit save started")] = null,
        [("saving, edited", "explicit requested")] = new SaveState.InFlight( 10, 20, 25, true, null, Task.CompletedTask ),
        [("saving, edited", "completed, covering")] = new SaveState.Clean( 20, null ),
        [("saving, edited", "completed, partial")] = new SaveState.Dirty( 25, 20, null ),
        [("saving, edited", "completed, failed")] = new SaveState.Dirty( 10, 20, Failed ),
        [("saving, edited", "completed, needs change")] = new SaveState.Dirty( 10, 20, Failed ),
        [("saving, edited", "retry restarted")] = new SaveState.InFlight( 10, 20, 25, false, null, Task.CompletedTask ) { RetryRestarted = true },
        [("saving, edited", "adopted")] = null,

        [("saving, explicit queued, failed", "edited")] = new SaveState.InFlight( 10, Now, Now, true, Before, Task.CompletedTask ),
        [("saving, explicit queued, failed", "autosave started")] = null,
        [("saving, explicit queued, failed", "explicit save started")] = null,
        [("saving, explicit queued, failed", "explicit requested")] = new SaveState.InFlight( 10, 20, null, true, Before, Task.CompletedTask ),
        [("saving, explicit queued, failed", "completed, covering")] = new SaveState.Clean( 20, null ),
        [("saving, explicit queued, failed", "completed, partial")] = new SaveState.Dirty( Now, 20, null ),
        [("saving, explicit queued, failed", "completed, failed")] = new SaveState.Dirty( 10, 20, FailedTwice ),
        [("saving, explicit queued, failed", "completed, needs change")] = new SaveState.Dirty( 10, 20, FailedForGood ),
        [("saving, explicit queued, failed", "retry restarted")] = new SaveState.InFlight( 10, 20, null, true, Restarted, Task.CompletedTask )
        {
            RetryRestarted = true
        },
        [("saving, explicit queued, failed", "adopted")] = null
    };

    public static IEnumerable<object[]> Pairs( ) =>
        from state in States.Keys
        from change in Changes.Keys
        select new object[] { state, change };

    [Theory]
    [MemberData( nameof( Pairs ) )]
    public void EveryChangeOfEveryStateLeadsWhereTheTableSays( string state, string change )
    {
        var expected = Table[(state, change)];
        if ( expected is null )
        {
            Assert.Throws<InvalidOperationException>( ( ) => States[state].After( Changes[change] ) );

            return;
        }

        Assert.Equal( expected, States[state].After( Changes[change] ) );
    }

    [Fact]
    public void TheTableListsEveryPairOnce( ) => Assert.Equal( States.Count * Changes.Count, Table.Count );

    /// <summary>
    /// A completion is a worker's arrival, which the owner takes in any state: one that comes when no save runs changes nothing, as a
    /// failed one only notes its failure.
    /// </summary>
    [Fact]
    public void ASaveThatCompletesWhenNoneRunsChangesNothing( )
    {
        var completed = new SaveEvent.Completed( Now, Covered: true, null );
        var clean = States["clean, failed"];
        var dirty = States["dirty"];

        Assert.Same( clean, clean.After( completed ) );
        Assert.Same( dirty, dirty.After( completed ) );
    }

    [Fact]
    public void AnEditIsNeitherInPlaceNorConfirmed( )
    {
        var versions = new SessionVersions( 0, 0, 0 );

        var edited = versions with { Edited = 1 };

        Assert.False( edited.IsInPlace );
        Assert.False( edited.IsConfirmed );
    }

    [Fact]
    public void AFileInPlaceWithAnErrorAfterItIsInPlaceButNotConfirmed( )
    {
        var versions = new SessionVersions( 1, 0, 0 );

        var inPlace = versions with { InPlace = 1 };

        Assert.True( inPlace.IsInPlace );
        Assert.False( inPlace.IsConfirmed );
    }

    [Fact]
    public void AConfirmedSaveIsBothInPlaceAndConfirmed( )
    {
        var versions = new SessionVersions( 1, 0, 0 );

        var confirmed = versions with { InPlace = 1, Confirmed = 1 };

        Assert.True( confirmed.IsInPlace );
        Assert.True( confirmed.IsConfirmed );
    }

    [Fact]
    public void AnEditMadeDuringASaveLeavesVersionsNotInPlaceAndUnconfirmed( )
    {
        var versions = new SessionVersions( 2, 0, 0 );

        var saved = versions with { InPlace = 1, Confirmed = 1 };

        Assert.False( saved.IsInPlace );
        Assert.False( saved.IsConfirmed );
    }
}
