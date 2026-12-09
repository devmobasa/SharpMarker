using SharpMarker.Config;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed class WhatsNewStoreTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-whats-new-" );

    private AppPaths Paths => AppPaths.ForProfile( _root.FullName );

    private string RecordPath => Path.Combine( _root.FullName, "whats-new.json" );

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AnUnrecordedProfileStartsQuietlyWhetherOrNotItHasOtherFiles( bool existing )
    {
        var paths = Paths;
        if ( existing )
        {
            File.WriteAllText( paths.Onboarding, "{}" );
        }

        Assert.False( WhatsNewStore.Take( paths, "1.0.0+build.1" ) );
        Assert.False( WhatsNewStore.Take( paths, "1.0.0+build.2" ) );
        Assert.Equal( """{"lastSeenVersion":"1.0.0"}""", File.ReadAllText( RecordPath ) );
    }

    [Fact]
    public void HostStartupOnlyRecordsTheFirstVersionAndSettingsTakesEachUpgradeOnce( )
    {
        var paths = Paths;
        WhatsNewStore.Seed( paths, "1.0.0-rc.1" );
        WhatsNewStore.Seed( paths, "1.0.0-rc.2" );

        Assert.True( WhatsNewStore.Take( paths, "1.0.0-rc.2+build.1" ) );
        Assert.False( WhatsNewStore.Take( paths, "1.0.0-rc.2+build.2" ) );
        Assert.True( WhatsNewStore.Take( paths, "1.0.0" ) );
        Assert.False( WhatsNewStore.Take( paths, "1.0.0-rc.2" ) );
        Assert.False( WhatsNewStore.Take( paths, "1.0.0" ) );
        Assert.True( WhatsNewStore.Take( paths, "1.0.1" ) );
    }

    [Fact]
    public void TheInstalledReleaseNoticeNeedsAnUpgradeThatHasNotBeenSeenOrAnnounced( )
    {
        var paths = Paths;
        Assert.Null( WhatsNewStore.PendingNotice( paths, "1.0.1", lastNotified: null ) );
        WhatsNewStore.Seed( paths, "1.0.0" );

        Assert.Equal( "1.0.1", WhatsNewStore.PendingNotice( paths, "1.0.1+build.1", lastNotified: null ) );
        Assert.Null( WhatsNewStore.PendingNotice( paths, "1.0.1+build.2", lastNotified: "1.0.1" ) );
        Assert.Null( WhatsNewStore.PendingNotice( paths, "1.0.1", lastNotified: "1.0.2" ) );
        Assert.True( WhatsNewStore.Take( paths, "1.0.1" ) );
        Assert.Null( WhatsNewStore.PendingNotice( paths, "1.0.1", lastNotified: null ) );
    }

    [Fact]
    public async Task ConcurrentSettingsLaunchesOfferTheCardAtMostOnce( )
    {
        var paths = Paths;
        WhatsNewStore.Seed( paths, "1.0.0" );

        var visits = await Task.WhenAll( Task.Run( ( ) => WhatsNewStore.Take( paths, "1.0.1" ) ),
            Task.Run( ( ) => WhatsNewStore.Take( paths, "1.0.1" ) ) );

        Assert.Single( visits, shown => shown );
    }

    [Theory]
    [InlineData( "{" )]
    [InlineData( "{}" )]
    [InlineData( """{"lastSeenVersion":null}""" )]
    [InlineData( """{"lastSeenVersion":"unknown"}""" )]
    [InlineData( """{"schemaVersion":2,"lastSeenVersion":"1.0.0"}""" )]
    public void ARecordThatCannotBeUsedStaysInPlace( string content )
    {
        var paths = Paths;
        File.WriteAllText( RecordPath, content );

        WhatsNewStore.Seed( paths, "1.0.1" );

        Assert.False( WhatsNewStore.Take( paths, "1.0.1" ) );
        Assert.Equal( content, File.ReadAllText( RecordPath ) );
    }

    [Fact]
    public void AnUnknownBuildDoesNotCreateTheRecord( )
    {
        var paths = Paths;

        WhatsNewStore.Seed( paths, null );

        Assert.False( WhatsNewStore.Take( paths, "unknown" ) );
        Assert.False( File.Exists( RecordPath ) );
    }

    public void Dispose( ) => _root.Delete( recursive: true );
}
