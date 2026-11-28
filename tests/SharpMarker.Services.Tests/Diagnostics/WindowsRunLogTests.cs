using System.Security.AccessControl;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Services.Tests;

public sealed class WindowsRunLogTests
{
    [Fact]
    public void EachRunBeginsWithAHeadingThatNamesTheAppThatWroteIt( )
    {
        Assert.Equal( "# Wayscriber diagnostic log (Windows)", WindowsRunLog.Heading( WindowsLogHost.Preview ) );
        Assert.Equal( "# Wayscriber Settings diagnostic log (Windows)", WindowsRunLog.Heading( WindowsLogHost.Configurator ) );
    }

    [Fact]
    public void WritesOnlyEnabledLevelsAndKeepsPreviewAndSettingsInSeparateRuns( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Exercises Windows profile storage." );
        using var paths = new TestProfile( new( ) { MinimumLevel = LogLevel.Warning } );
        using ( var preview = new WindowsRunLog( paths.Paths, WindowsLogHost.Preview, TimeProvider.System ) )
        {
            using var settings = new WindowsRunLog( paths.Paths, WindowsLogHost.Configurator, TimeProvider.System );
            settings.Record( LogLevel.Information, "settings.started" );
            settings.Record( LogLevel.Warning, "settings.notice", "line\nbreak" );
            preview.Record( LogLevel.Error, "preview.error" );
        }

        var logs = Directory.GetFiles( paths.Logs, "*.log", SearchOption.AllDirectories ).Select( File.ReadAllText ).ToArray( );
        Assert.Equal( 2, logs.Length );
        var settingsLog = Assert.Single( logs, log => log.StartsWith( "# Wayscriber Settings diagnostic log (Windows)", StringComparison.Ordinal ) );
        Assert.Contains( "settings.notice\tline break", settingsLog, StringComparison.Ordinal );
        Assert.DoesNotContain( "settings.started", settingsLog, StringComparison.Ordinal );
        var previewLog = Assert.Single( logs, log => log.StartsWith( "# Wayscriber diagnostic log (Windows)", StringComparison.Ordinal ) );
        Assert.Contains( "preview.error", previewLog, StringComparison.Ordinal );
        if ( OperatingSystem.IsWindows( ) )
        {
            foreach ( var path in Directory.GetFiles( paths.Logs, "*.log", SearchOption.AllDirectories ) )
            {
                Assert.True( new FileInfo( path ).GetAccessControl( AccessControlSections.Access ).AreAccessRulesProtected );
            }
        }
    }

    [Fact]
    public void ValidAliasesAndUnrelatedUnknownKeysKeepLoggingAvailable( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Exercises Windows profile storage." );
        using var paths = new TestProfile( new( ) );
        File.WriteAllText( paths.Paths.Config, """{"logging":{"FileEnabled":true},"loggingNotes":true}""" );
        var log = new WindowsRunLog( paths.Paths, WindowsLogHost.Preview, TimeProvider.System );
        using ( log )
        {
            log.Record( LogLevel.Information, "preview.start" );
        }

        Assert.Equal( WindowsLogStatus.Writing, log.Status );
        var path = Assert.Single( Directory.GetFiles( paths.Logs, "*.log", SearchOption.AllDirectories ) );
        Assert.Contains( "preview.start", File.ReadAllText( path ), StringComparison.Ordinal );
    }

    [Fact]
    public void DisabledFileLoggingDoesNotCreateARun( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Exercises Windows profile storage." );
        using var paths = new TestProfile( new( ) { FileEnabled = false } );
        using ( var log = new WindowsRunLog( paths.Paths, WindowsLogHost.Preview, TimeProvider.System ) )
        {
            log.Record( LogLevel.Error, "preview.error" );
        }

        Assert.False( Directory.Exists( paths.Logs ) );
    }

    [Fact]
    public void RotationKeepsOnlyTheCurrentAndPreviousSegments( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Exercises Windows profile storage." );
        using var paths = new TestProfile( new( ) );
        var payload = new byte[512 * 1024];
        using ( var run = WindowsLogFiles.Open( paths.Logs, TimeProvider.System ) )
        {
            for ( byte segment = 1; segment <= 3; segment++ )
            {
                payload[0] = segment;
                run.Write( payload );
                run.Write( payload );
            }
        }

        var directory = Assert.Single( Directory.GetDirectories( paths.Logs ) );
        Assert.Equal( new[] { "current.log", "previous.log" }, Directory.GetFiles( directory ).Select( Path.GetFileName ).Order( ) );
        Assert.Equal( 3, File.ReadAllBytes( Path.Combine( directory, "current.log" ) )[0] );
        Assert.Equal( 2, File.ReadAllBytes( Path.Combine( directory, "previous.log" ) )[0] );
    }

    [Fact]
    public void UnavailableLogDirectoryLeavesTheHostUsable( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Exercises Windows profile storage." );
        using var paths = new TestProfile( new( ) );
        File.WriteAllText( paths.Logs, "existing file" );
        var log = new WindowsRunLog( paths.Paths, WindowsLogHost.Preview, TimeProvider.System );
        using ( log )
        {
            log.Record( LogLevel.Error, "preview.error" );
        }

        Assert.Equal( WindowsLogStatus.Unavailable, log.Status );
        Assert.Equal( "existing file", File.ReadAllText( paths.Logs ) );
    }

    [Theory]
    [InlineData( "current.log", FileShare.ReadWrite )]
    [InlineData( "previous.log", FileShare.ReadWrite | FileShare.Delete )]
    public void RotationResumesAfterReaderClosesWithoutExceedingTheSegmentLimit( string heldSegment, FileShare sharing )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Exercises Windows profile storage." );
        using var paths = new TestProfile( new( ) );
        using var run = WindowsLogFiles.Open( paths.Logs, TimeProvider.System );
        var segment = new byte[1024 * 1024];
        Assert.True( run.Write( segment ) );
        var directory = Assert.Single( Directory.GetDirectories( paths.Logs ) );
        if ( heldSegment == "previous.log" )
        {
            Assert.True( run.Write( segment ) );
        }

        using ( var viewer = File.Open( Path.Combine( directory, heldSegment ), FileMode.Open, FileAccess.Read, sharing ) )
        {
            Assert.False( run.Write( [1] ) );
            Assert.Equal( segment.Length, viewer.Length );
        }

        Assert.True( run.Write( [2] ) );
        using var latest = File.Open( Path.Combine( directory, "current.log" ), FileMode.Open, FileAccess.Read, FileShare.ReadWrite );
        Assert.Equal( 2, latest.ReadByte( ) );
        Assert.Equal( -1, latest.ReadByte( ) );
    }

    [Fact]
    public async Task ShutdownRecordsDroppedEntriesEvenWhileRotationIsBlocked( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Exercises Windows profile storage." );
        using var paths = new TestProfile( new( ) );
        var writing = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        using var log = new WindowsRunLog( paths.Paths, WindowsLogHost.Preview, TimeProvider.System );
        log.StatusChanged += ( ) =>
        {
            if ( log.Status == WindowsLogStatus.Writing )
            {
                writing.TrySetResult( );
            }
        };
        if ( log.Status == WindowsLogStatus.Writing )
        {
            writing.TrySetResult( );
        }

        var stop = TestContext.Current.CancellationToken;
        await writing.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), stop );
        var run = Assert.Single( Directory.GetDirectories( paths.Logs ) );
        using var viewer = File.Open( Path.Combine( run, "current.log" ), FileMode.Open, FileAccess.Read, FileShare.ReadWrite );
        var sample = new string( 'x', 256 );
        for ( var batch = 0; batch < 100 && log.Status == WindowsLogStatus.Writing; batch++ )
        {
            for ( var index = 0; index < 128; index++ )
            {
                log.Record( LogLevel.Information, sample, sample );
            }

            await Task.Delay( 15, stop );
        }

        Assert.Equal( WindowsLogStatus.RotationBlocked, log.Status );
        log.Dispose( );
        var summary = File.ReadAllText( Path.Combine( run, "dropped.txt" ) );
        Assert.Contains( "log.dropped", summary, StringComparison.Ordinal );
        Assert.True( long.Parse( summary.TrimEnd( ).Split( '\t' )[^1], System.Globalization.CultureInfo.InvariantCulture ) > 0 );
    }

    [Fact]
    public void RetentionSkipsTheOldestRunWhileItHoldsItsLeaseWithNoLogFileOpen( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Exercises Windows profile storage." );
        using var paths = new TestProfile( new( ) );
        Directory.CreateDirectory( paths.Logs );
        var run = Path.Combine( paths.Logs, $"run-0000000000000000001-{Guid.NewGuid( ):N}" );
        var lockPath = $"{run}.lock";
        using ( var lease = NativeFiles.TryLock( lockPath ) )
        {
            Assert.NotNull( lease );
            Directory.CreateDirectory( run );
            File.WriteAllText( Path.Combine( run, "previous.log" ), "first" );
            File.WriteAllText( Path.Combine( run, "current.log" ), "second" );
            for ( var index = 0; index < 10; index++ )
            {
                using var active = WindowsLogFiles.Open( paths.Logs, TimeProvider.System );
                active.Write( [1, 2, 3] );
            }

            Assert.Equal( "first", File.ReadAllText( Path.Combine( run, "previous.log" ) ) );
            Assert.Equal( "second", File.ReadAllText( Path.Combine( run, "current.log" ) ) );
        }

        using ( WindowsLogFiles.Open( paths.Logs, TimeProvider.System ) )
        {
            Assert.False( Directory.Exists( run ) );
            Assert.False( File.Exists( lockPath ) );
        }
    }

    private sealed class TestProfile : IDisposable
    {
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory( "sharpmarker-windows-log-" );

        internal TestProfile( LoggingConfig policy )
        {
            Paths = AppPaths.ForProfile( _directory.FullName );
            var store = new ConfigurationStore( Paths );
            var load = store.Load( );
            Assert.True( store.Save( load.Config with { Logging = policy }, load.Version ).Success );
        }

        internal AppPaths Paths { get; }

        internal string Logs => WindowsRunLog.DirectoryFor( Paths );

        public void Dispose( ) => _directory.Delete( recursive: true );
    }
}
