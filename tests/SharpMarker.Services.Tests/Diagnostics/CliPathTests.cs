using SharpMarker.Config.Storage;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Services.Tests;

public sealed class CliPathTests
{
    [Fact]
    public void MacInstallationCreatesAPrivateLinkWithoutShadowingTheShellCommand( )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            return;
        }

        using var folder = new PathFixture( );
        var source = folder.InstalledMacExecutable( );
        var destination = folder.PathTo( ".local", "share", "wayscriber", "bin" );
        var shared = Directory.CreateDirectory( folder.PathTo( "homebrew" ) ).FullName;
        var shellCommand = folder.WriteExecutable( "tools", "wayscriber" );

        var first = CliPath.InstallMac( source, folder.Root, [shared] );
        var repeat = CliPath.InstallMac( source, folder.Root, [destination] );
        var inShell = CliPath.Inspect( [shared, Path.GetDirectoryName( shellCommand )!, destination], windows: false );

        var linked = Path.Combine( destination, "wayscriber" );
        Assert.Equal( new CliPathResult( CliPathOutcome.NeedsShellPath, linked ), first );
        Assert.Equal( new CliPathResult( CliPathOutcome.Present, linked ), repeat );
        Assert.Equal( source, File.ResolveLinkTarget( linked, returnFinalTarget: true )?.FullName );
        Assert.Equal( shellCommand, inShell?.Path );
        Assert.Empty( Directory.GetFileSystemEntries( shared ) );
    }

    [Fact]
    public void MacInstallationRefusesAnEarlierExecutableEvenInADifferentDirectory( )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            return;
        }

        using var folder = new PathFixture( );
        var source = folder.InstalledMacExecutable( );
        var existing = folder.WriteExecutable( "first", "wayscriber" );
        var destination = folder.PathTo( ".local", "share", "wayscriber", "bin" );

        var result = CliPath.InstallMac( source, folder.Root, [Path.GetDirectoryName( existing )!] );

        Assert.Equal( new CliPathResult( CliPathOutcome.Collision, existing ), result );
        Assert.Equal( "existing", File.ReadAllText( existing ) );
        Assert.False( Directory.Exists( destination ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void MacFindsTheOccupiedDestinationAfterTheInstalledBundleMoves( bool onPath )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            return;
        }

        using var folder = new PathFixture( );
        var source = folder.InstalledMacExecutable( );
        var destination = folder.PathTo( ".local", "share", "wayscriber", "bin" );
        var linked = Path.Combine( destination, "wayscriber" );
        var moved = folder.PathTo( "Applications", "Moved Wayscriber.app", "Contents", "MacOS", "Wayscriber" );
        var first = CliPath.InstallMac( source, folder.Root, [] );

        Directory.Move( folder.PathTo( "Applications", "Wayscriber.app" ), folder.PathTo( "Applications", "Moved Wayscriber.app" ) );
        var result = CliPath.InstallMac( moved, folder.Root, onPath ? [destination] : [] );

        Assert.Equal( new CliPathResult( CliPathOutcome.NeedsShellPath, linked ), first );
        Assert.Equal( new CliPathResult( CliPathOutcome.DestinationOccupied, linked ), result );
        Assert.Equal( source, new FileInfo( linked ).LinkTarget );
    }

    [Fact]
    public void MacReportsTheOccupiedDestinationThroughTheCommandFolderAndItsAlias( )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            return;
        }

        using var folder = new PathFixture( );
        var source = folder.InstalledMacExecutable( );
        var older = folder.WriteExecutable( "Applications", "Older Wayscriber.app", "Contents", "MacOS", "Wayscriber" );
        var destination = folder.PathTo( ".local", "share", "wayscriber", "bin" );
        var alias = folder.PathTo( "bin" );

        CliPath.InstallMac( older, folder.Root, [] );
        Directory.CreateSymbolicLink( alias, destination );

        var direct = CliPath.InstallMac( source, folder.Root, [destination] );
        var aliased = CliPath.InstallMac( source, folder.Root, [alias] );

        var linked = Path.Combine( destination, "wayscriber" );
        Assert.Equal( new CliPathResult( CliPathOutcome.DestinationOccupied, linked ), direct );
        Assert.Equal( new CliPathResult( CliPathOutcome.DestinationOccupied, Path.Combine( alias, "wayscriber" ) ), aliased );
        Assert.Equal( older, new FileInfo( linked ).LinkTarget );
    }

    [Fact]
    public void MacInstallationDoesNotFollowACustomBinLinkOutsideTheHomeDirectory( )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            return;
        }

        using var folder = new PathFixture( );
        var shared = Directory.CreateDirectory( folder.PathTo( "shared" ) ).FullName;
        var home = folder.PathTo( "home" );
        var source = folder.WriteExecutable( "home", "Applications", "Wayscriber.app", "Contents", "MacOS", "Wayscriber" );
        var local = Directory.CreateDirectory( Path.Combine( home, ".local", "share", "wayscriber" ) ).FullName;
        Directory.CreateSymbolicLink( Path.Combine( local, "bin" ), shared );

        var result = CliPath.InstallMac( source, home, [shared] );

        Assert.Equal( CliPathOutcome.Failed, result.Outcome );
        Assert.Empty( Directory.GetFileSystemEntries( shared ) );
    }

    [Fact]
    public void MacCreatesTheLinkOnlyAfterTheAppMovesFromDownloadsToApplications( )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            return;
        }

        using var folder = new PathFixture( );
        var downloaded = folder.WriteExecutable( "Downloads", "Wayscriber.app", "Contents", "MacOS", "Wayscriber" );
        var destination = folder.PathTo( ".local", "share", "wayscriber", "bin" );

        var before = CliPath.InstallMac( downloaded, folder.Root, [] );

        Assert.Equal( CliPathOutcome.NeedsApplications, before.Outcome );
        Assert.False( Directory.Exists( destination ) );

        Directory.CreateDirectory( folder.PathTo( "Applications" ) );
        Directory.Move( folder.PathTo( "Downloads", "Wayscriber.app" ), folder.PathTo( "Applications", "Wayscriber.app" ) );
        var installed = folder.PathTo( "Applications", "Wayscriber.app", "Contents", "MacOS", "Wayscriber" );
        var after = CliPath.InstallMac( installed, folder.Root, [] );

        Assert.Equal( CliPathOutcome.NeedsShellPath, after.Outcome );
        Assert.Equal( installed, File.ResolveLinkTarget( Path.Combine( destination, "wayscriber" ), returnFinalTarget: true )?.FullName );
    }

    [Fact]
    public void MacReadsTheVersionFromTheBundleBehindTheFirstLink( )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            return;
        }

        using var folder = new PathFixture( );
        var source = folder.InstalledMacExecutable( );
        var plist = folder.WriteFile( "Applications", "Wayscriber.app", "Contents", "Info.plist" );
        File.WriteAllText( plist, """
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
            <plist version="1.0">
              <dict>
                <key>CFBundleExecutable</key>
                <string>Wayscriber</string>
                <key>CFBundleShortVersionString</key>
                <string>1.2.3</string>
                <key>CFBundleVersion</key>
                <string>1</string>
              </dict>
            </plist>
            """ );
        var destination = folder.PathTo( ".local", "share", "wayscriber", "bin" );
        CliPath.InstallMac( source, folder.Root, [] );

        var found = CliPath.Inspect( [destination], windows: false );

        Assert.Equal( Path.Combine( destination, "wayscriber" ), found?.Path );
        Assert.Equal( "1.2.3", found?.Version );
    }

    [Fact]
    public void WindowsUsesTheFirstCommandInPathAndReadsVersionWithoutStartingIt( )
    {
        using var folder = new PathFixture( );
        var first = folder.WriteFile( "first", "wayscriber.exe" );
        File.Copy( typeof( CliPathTests ).Assembly.Location, first, overwrite: true );
        var second = folder.WriteFile( "second", "wayscriber.exe" );

        var found = CliPath.Inspect( [Path.GetDirectoryName( first )!, Path.GetDirectoryName( second )!], windows: true );

        Assert.Equal( first, found?.Path );
        Assert.NotNull( found?.Version );
    }

    [Fact]
    public void WindowsChecksTheExtensionsTheShellUsesBeforeAppendingTheUserPath( )
    {
        using var folder = new PathFixture( );
        var first = folder.WriteFile( "first", "wayscriber.cmd" );
        folder.WriteFile( "bin", "wayscriber.exe" );
        var settings = folder.PathTo( "bundles", Guid.NewGuid( ).ToString( "N" ), "companion" );
        string? updated = null;

        var result = CliPath.InstallWindows( settings, [Path.GetDirectoryName( first )!], "%USERPROFILE%\\bin", value => updated = value );

        Assert.Equal( new CliPathResult( CliPathOutcome.Collision, first ), result );
        Assert.Null( updated );
    }

    [Fact]
    public void WindowsFindsAnEarlierPowerShellScriptWithStockPathExtensions( )
    {
        using var folder = new PathFixture( );
        var script = folder.WriteFile( "first", "wayscriber.ps1" );
        var own = folder.WriteFile( "bin", "wayscriber.exe" );
        var settings = folder.PathTo( "bundles", Guid.NewGuid( ).ToString( "N" ), "companion" );
        var folders = new[] { Path.GetDirectoryName( script )!, Path.GetDirectoryName( own )! };
        var previous = Environment.GetEnvironmentVariable( "PATHEXT" );
        string? updated = null;

        try
        {
            Environment.SetEnvironmentVariable( "PATHEXT", ".COM;.EXE;.BAT;.CMD;.VBS;.VBE;.JS;.JSE;.WSF;.WSH;.MSC" );
            var reading = CliPath.Inspect( folders, windows: true );
            var result = CliPath.InstallWindows( settings, [folders[0]], null, value => updated = value );

            Assert.Equal( script, reading?.Path );
            Assert.Equal( new CliPathResult( CliPathOutcome.Collision, script ), result );
            Assert.Null( updated );
        }
        finally
        {
            Environment.SetEnvironmentVariable( "PATHEXT", previous );
        }
    }

    [Fact]
    public void WindowsAppendsTheStableConsoleDirectoryAndPreservesTheOriginalUserPath( )
    {
        using var folder = new PathFixture( );
        var own = folder.WriteFile( "bin", "wayscriber.exe" );
        var parent = Path.GetDirectoryName( own )!;
        var first = folder.PathTo( "bundles", Guid.NewGuid( ).ToString( "N" ), "companion" );
        var update = folder.PathTo( "bundles", Guid.NewGuid( ).ToString( "N" ), "companion" );
        string? updated = null;

        var result = CliPath.InstallWindows( first, [], "%USERPROFILE%\\bin;", value => updated = value );
        var repeat = CliPath.InstallWindows( update, [parent], updated, _ => throw new InvalidOperationException( ) );

        Assert.Equal( new CliPathResult( CliPathOutcome.AddedOnWindows, own ), result );
        Assert.Equal( new CliPathResult( CliPathOutcome.Present, own ), repeat );
        Assert.Equal( $"%USERPROFILE%\\bin;{parent}", updated );
    }

    [Fact]
    public void WindowsDoesNotAddAnExtractedReleaseFolderToPath( )
    {
        using var folder = new PathFixture( );
        folder.WriteFile( "extracted", "wayscriber.exe" );
        var settings = folder.PathTo( "extracted", "companion" );

        var result = CliPath.InstallWindows( settings, [], null, _ => throw new InvalidOperationException( ) );

        Assert.Equal( CliPathOutcome.Unavailable, result.Outcome );
    }

    [Fact]
    public void WindowsReadsTheActiveVersionThroughTheSamePathAfterUpgradeAndRollback( )
    {
        using var folder = new PathFixture( );
        var launcher = folder.WriteFile( "bin", "wayscriber.exe" );
        var original = Guid.NewGuid( );
        var updated = Guid.NewGuid( );
        var originalExecutable = folder.WriteFile( "bundles", original.ToString( "N" ), "wayscriber.exe" );
        var updatedExecutable = folder.WriteFile( "bundles", updated.ToString( "N" ), "wayscriber.exe" );
        File.Copy( typeof( CliPathTests ).Assembly.Location, originalExecutable, overwrite: true );
        File.Copy( typeof( object ).Assembly.Location, updatedExecutable, overwrite: true );
        var pointer = folder.PathTo( "active-bundle" );
        string[] path = [Path.GetDirectoryName( launcher )!];

        File.WriteAllText( pointer, $"wayscriber-windows-preview-1\n{original:N}\n\n" );
        var first = CliPath.Inspect( path, windows: true );
        File.WriteAllText( pointer, $"wayscriber-windows-preview-1\n{updated:N}\n{original:N}\n" );
        var upgrade = CliPath.Inspect( path, windows: true );
        File.WriteAllText( pointer, $"wayscriber-windows-preview-1\n{original:N}\n{updated:N}\n" );
        var rollback = CliPath.Inspect( path, windows: true );

        Assert.Equal( launcher, first?.Path );
        Assert.NotNull( first?.Version );
        Assert.Equal( launcher, upgrade?.Path );
        Assert.NotNull( upgrade?.Version );
        Assert.NotEqual( first?.Version, upgrade?.Version );
        Assert.Equal( first, rollback );
    }

    [Fact]
    public void WindowsDirectInstallAppendsBinWhenActiveBundleIsAbsent( )
    {
        using var folder = new PathFixture( );
        var own = folder.WriteFile( "bin", "wayscriber.exe" );
        var parent = Path.GetDirectoryName( own )!;
        folder.WriteFile( "app", "wayscriber.exe" );
        var settings = folder.PathTo( "app", "companion" );
        var wrongLeaf = folder.PathTo( "app", "other" );
        string? updated = null;

        var result = CliPath.InstallWindows( settings, [], "%USERPROFILE%\\bin;", value => updated = value );
        var repeat = CliPath.InstallWindows( settings, [parent], updated, _ => throw new InvalidOperationException( ) );
        var rejected = CliPath.InstallWindows( wrongLeaf, [], null, _ => throw new InvalidOperationException( ) );

        Assert.Equal( new CliPathResult( CliPathOutcome.AddedOnWindows, own ), result );
        Assert.Equal( new CliPathResult( CliPathOutcome.Present, own ), repeat );
        Assert.Equal( $"%USERPROFILE%\\bin;{parent}", updated );
        Assert.Equal( CliPathOutcome.Unavailable, rejected.Outcome );
    }

    [Fact]
    public void WindowsDirectInstallReadsAppVersionAndDefersToActiveBundle( )
    {
        using var folder = new PathFixture( );
        var launcher = folder.WriteFile( "bin", "wayscriber.exe" );
        var direct = folder.WriteFile( "app", "wayscriber.exe" );
        var activeId = Guid.NewGuid( );
        var bundleExecutable = folder.WriteFile( "bundles", activeId.ToString( "N" ), "wayscriber.exe" );
        var settings = folder.PathTo( "app", "companion" );
        File.Copy( typeof( CliPathTests ).Assembly.Location, direct, overwrite: true );
        File.Copy( typeof( object ).Assembly.Location, bundleExecutable, overwrite: true );
        string[] path = [Path.GetDirectoryName( launcher )!];

        var directReading = CliPath.Inspect( path, windows: true );

        var pointer = folder.PathTo( "active-bundle" );
        File.WriteAllText( pointer, $"wayscriber-windows-preview-1\n{activeId:N}\n\n" );
        var bundleReading = CliPath.Inspect( path, windows: true );
        var rootWithPointer = WindowsBundlePath.RootFromSettings( settings );

        Assert.Equal( launcher, directReading?.Path );
        Assert.NotNull( directReading?.Version );
        Assert.Equal( launcher, bundleReading?.Path );
        Assert.NotNull( bundleReading?.Version );
        Assert.NotEqual( directReading?.Version, bundleReading?.Version );
        Assert.Null( rootWithPointer );
    }

    private sealed class PathFixture : IDisposable
    {
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory( );

        internal string Root => NativeFiles.ResolvePath( _directory.FullName );

        internal string PathTo( params string[] parts ) => Path.Combine( Root, Path.Combine( parts ) );

        internal string WriteFile( params string[] parts )
        {
            var path = PathTo( parts );
            Directory.CreateDirectory( Path.GetDirectoryName( path )! );
            File.WriteAllText( path, "existing" );

            return path;
        }

        [System.Runtime.Versioning.UnsupportedOSPlatform( "windows" )]
        internal string InstalledMacExecutable( ) => WriteExecutable( "Applications", "Wayscriber.app", "Contents", "MacOS", "Wayscriber" );

        [System.Runtime.Versioning.UnsupportedOSPlatform( "windows" )]
        internal string WriteExecutable( params string[] parts )
        {
            var path = WriteFile( parts );
            File.SetUnixFileMode( path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );

            return path;
        }

        public void Dispose( ) => _directory.Delete( recursive: true );
    }
}
