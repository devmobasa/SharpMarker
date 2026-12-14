using System.IO.Pipelines;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>
/// The Windows preview tells the Settings it opened which default session file's live lease it holds, whenever that changes. Settings takes
/// only that lease for its owner's, so the report goes out as the lease is taken and is withdrawn before the lease ends.
/// </summary>
public sealed class HeldSessionReportTests
{
    [Fact]
    public void ReleasingTheDefaultLeaseWithdrawsItsReportBeforeTheLeaseEnds( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var files = new PreviewSessionFiles( directory.Root, deferredDefault: true );
        var path = directory.File( "default.wayscriber" );
        var lease = new FakeLease( );
        var reports = new List<(string? Held, bool LeaseEnded)>( );
        files.HeldDefaultChanged += ( ) => reports.Add( (files.HeldDefaultPath, lease.Ended) );

        files.SetDefaultPath( path );
        files.AdoptDefaultOwnership( lease );
        files.ReleaseDefaultOwnership( );
        files.ReleaseDefaultOwnership( );

        Assert.Equal( new (string?, bool)[] { (null, false), (path, false), (null, false) }, reports );
        Assert.True( lease.Ended );
    }

    [AvaloniaFact]
    public async Task SettingsHearsTheHeldDefaultAsItOpensAndWhenTheLeaseIsWithdrawnOrTakenAgain( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var panel = PanelTestFactory.Create( windowed: true, ( ) => { } );
        using var closing = PanelTestFactory.Closing( panel );
        using var files = new PreviewSessionFiles( directory.Root, deferredDefault: true );
        var path = directory.File( "default.wayscriber" );
        files.SetDefaultPath( path );
        files.AdoptDefaultOwnership( new FakeLease( ) );
        var pipe = new Pipe( );
        using var reader = new StreamReader( pipe.Reader.AsStream( ) );
        Task feeding;
        using ( var feed = new PreviewMonitorFeed( panel, files ) )
        {
            feeding = feed.FeedAsync( pipe.Writer.AsStream( ), TestContext.Current.CancellationToken );
            await ReadUntilAsync( reader, path );

            files.ReleaseDefaultOwnership( );
            await ReadUntilAsync( reader, null );

            files.AdoptDefaultOwnership( new FakeLease( ) );
            await ReadUntilAsync( reader, path );
        }

        await feeding.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
    }

    [Fact]
    public void OnlyWindowsSettingsGetsAFeedAndOnlyThatFeedAsksForTheSessionFiles( )
    {
        var asked = false;
        var about = PreviewMonitorFeed.ForSettings( null!, new LaunchAbout( default ), ( ) =>
        {
            asked = true;

            return null;
        } );

        Assert.Null( about );
        Assert.False( asked );
    }

    /// <summary>Reads snapshots until one names <paramref name="held"/>; each replaces the last, so an older one on the way is no failure.</summary>
    private static async Task ReadUntilAsync( StreamReader reader, string? held )
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        limit.CancelAfter( TimeSpan.FromSeconds( 5 ) );
        while ( await reader.ReadLineAsync( limit.Token ) is { } line )
        {
            if ( MonitorDiscoveryProtocol.Read( line ) is { } snapshot && snapshot.WindowsHeldSession == held )
            {
                return;
            }
        }

        Assert.Fail( "The feed ended before it reported the expected session file." );
    }

    private sealed class FakeLease : IDisposable
    {
        internal bool Ended { get; private set; }

        public void Dispose( ) => Ended = true;
    }
}
