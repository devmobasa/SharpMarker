using SharpMarker.App;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class SessionPersistenceTests
{
    [Theory]
    [InlineData( 3600000, 1000, 0 )]
    [InlineData( 3600000, 5000, 3 )]
    [InlineData( 1000, 10000, 8 )]
    public void ReloadedBackoffUsesTheLastFailureTime( int originalMs, int reloadedMs, int remainingSeconds )
    {
        using var directory = new TestDirectory( );
        var time = new ManualTimeProvider( timestamp: 0, frequency: 1, utcNow: ClockOrigin );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, time, result => queue.Post( result ) );
        owner.Settings = new( ) { AutosaveSeconds = 1, AutosaveIdleMs = 1000, AutosaveFailureBackoffMs = originalMs };
        var session = Session.Create( );
        owner.Start( session );
        session = session with { Info = session.Info with { Name = "Edited" } };
        owner.Observe( session );
        time.Advance( TimeSpan.FromSeconds( 1 ) );
        Directory.CreateDirectory( directory.Path );
        owner.Save( session );
        owner.Wait( );
        var failures = 0;
        queue.Drain( result =>
        {
            using ( result )
            {
                Assert.NotNull( owner.Accept( Assert.IsType<SaveCompleted>( result ) ) );
                failures++;
            }
        } );

        Assert.Equal( 1, failures );
        time.Advance( TimeSpan.FromSeconds( 2 ) );
        owner.Settings = owner.Settings with { AutosaveFailureBackoffMs = reloadedMs };
        Assert.Equal( TimeSpan.FromSeconds( remainingSeconds ), owner.NextDelay( false ) );
        Assert.Equal( remainingSeconds == 0, owner.Due( false ) );
        time.Advance( TimeSpan.FromSeconds( remainingSeconds ) );
        Assert.True( owner.Due( false ) );
        Assert.Equal( TimeSpan.Zero, owner.NextDelay( false ) );
    }

    [Theory]
    [InlineData( true, 18 )]
    [InlineData( false, 13 )]
    public void ReloadedAutosaveWaitsKeepTheirEditAnchors( bool idle, int remainingSeconds )
    {
        using var directory = new TestDirectory( );
        var time = new ManualTimeProvider( timestamp: 0, frequency: 1, utcNow: ClockOrigin );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, time, result => queue.Post( result ) );
        owner.Settings = new( ) { AutosaveSeconds = 60, AutosaveIdleMs = 3600000 };
        var session = Session.Create( );
        owner.Start( session );
        session = session with { Info = session.Info with { Name = "First edit" } };
        owner.Observe( session );
        time.Advance( TimeSpan.FromSeconds( 5 ) );
        session = session with { Info = session.Info with { Name = "Last edit" } };
        owner.Observe( session );
        time.Advance( TimeSpan.FromSeconds( 2 ) );
        Assert.False( owner.Due( false ) );

        if ( idle )
        {
            owner.Settings = owner.Settings with { AutosaveIdleMs = 1000 };
        }
        else
        {
            owner.Settings = owner.Settings with { AutosaveSeconds = 6 };
        }

        Assert.True( owner.Due( false ) );
        Assert.Equal( TimeSpan.Zero, owner.NextDelay( false ) );
        if ( idle )
        {
            owner.Settings = owner.Settings with { AutosaveIdleMs = 20000 };
        }
        else
        {
            owner.Settings = owner.Settings with { AutosaveSeconds = 20 };
        }

        Assert.False( owner.Due( false ) );
        Assert.Equal( TimeSpan.FromSeconds( remainingSeconds ), owner.NextDelay( false ) );
        time.Advance( TimeSpan.FromSeconds( remainingSeconds ) );
        Assert.True( owner.Due( false ) );
        Assert.Equal( TimeSpan.Zero, owner.NextDelay( false ) );
    }
}
