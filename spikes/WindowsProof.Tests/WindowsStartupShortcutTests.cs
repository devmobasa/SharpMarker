using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using SharpMarker.Config.Storage;
using SharpMarker.WindowsLauncher;

namespace SharpMarker.WindowsProof.Tests;

[SupportedOSPlatform( "windows" )]
public sealed class WindowsStartupShortcutTests
{
    [Fact]
    public void AnOptInShortcutRoundTripsWithTheStableBackgroundCommandAndCanBeRemoved( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Windows serializes Startup shortcuts through the Shell Link COM object." );
        using var fixture = new StartupFixture( );
        var installation = fixture.Installation;
        var startup = fixture.Startup;
        Assert.Equal( WindowsStartupRegistration.Absent, startup.Status( ) );
        Assert.Equal( WindowsStartupRegistration.Registered, startup.Enable( ) );

        var bytes = File.ReadAllBytes( startup.ShortcutPath );
        var shortcut = WindowsShellShortcut.Read( bytes );
        Assert.Equal( installation.Launcher, shortcut.Target, ignoreCase: true );
        Assert.Equal( installation.Root, shortcut.WorkingDirectory, ignoreCase: true );
        Assert.Equal( WindowsPreviewStartup.BackgroundArgument, shortcut.Arguments );
        Assert.Equal( ShellShortcutDefaults.ShowNormal, shortcut.ShowCommand );
        Assert.Equal( ShellShortcutDefaults.NoHotkey, shortcut.Hotkey );
        Assert.Equal( ShellShortcutDefaults.NoIconPath, shortcut.IconPath );
        Assert.Equal( ShellShortcutDefaults.DefaultIconIndex, shortcut.IconIndex );
        Assert.Equal( WindowsStartupRegistration.Registered, startup.Status( ) );
        Assert.Equal( WindowsStartupRegistration.Registered, startup.Enable( ) );
        Assert.Equal( bytes, File.ReadAllBytes( startup.ShortcutPath ) );

        fixture.Upgrade( );
        Assert.Equal( WindowsStartupRegistration.Registered, startup.Status( ) );
        Assert.Equal( bytes, File.ReadAllBytes( startup.ShortcutPath ) );

        Assert.Equal( WindowsStartupRegistration.Absent, startup.Disable( ) );
        Assert.False( File.Exists( startup.ShortcutPath ) );
        Assert.Equal( WindowsStartupRegistration.Absent, startup.Disable( ) );
    }

    [Fact]
    public void AForeignOrEditedEntryAtTheSameNameIsPreserved( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Windows serializes Startup shortcuts through the Shell Link COM object." );
        using var fixture = new StartupFixture( );
        var startup = fixture.Startup;
        startup.Enable( );
        var original = File.ReadAllBytes( startup.ShortcutPath );
        var owned = WindowsShellShortcut.Read( original );
        var otherInstallation = new WindowsPreviewInstallation( Path.Combine( fixture.Installation.Root, "another-installation" ) );
        var other = new WindowsPreviewStartup( otherInstallation, Path.GetDirectoryName( startup.ShortcutPath )! );
        Assert.Equal( WindowsStartupRegistration.Collision, other.Status( ) );
        Assert.Throws<IOException>( ( ) => other.Disable( ) );
        Assert.Equal( original, File.ReadAllBytes( startup.ShortcutPath ) );

        AssertPreservedCollision( startup, WindowsShellShortcut.Write( owned with { Description = "Manual shortcut" } ) );
        AssertPreservedCollision( startup, WindowsShellShortcut.Write( owned with { Arguments = "--open-settings" } ) );
        AssertPreservedCollision( startup, WindowsShellShortcut.Write( owned with { ShowCommand = 3 } ) );
        AssertPreservedCollision( startup, WindowsShellShortcut.Write( owned with { Hotkey = 0x024B } ) );
        AssertPreservedCollision( startup, WindowsShellShortcut.Write( owned with { IconPath = fixture.Installation.Launcher, IconIndex = 1 } ) );
        AssertPreservedCollision( startup, "unreadable foreign entry"u8.ToArray( ) );
    }

    [Fact]
    public void AnOrphanedOwnedShortcutCanStillBeRemoved( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Windows serializes Startup shortcuts through the Shell Link COM object." );
        using var fixture = new StartupFixture( );
        var startup = fixture.Startup;
        startup.Enable( );
        File.Delete( fixture.Installation.Launcher );

        Assert.Equal( WindowsStartupRegistration.MissingLauncher, startup.Status( ) );
        Assert.ThrowsAny<IOException>( ( ) => startup.Enable( ) );
        Assert.Equal( WindowsStartupRegistration.Absent, startup.Disable( ) );
        Assert.False( File.Exists( startup.ShortcutPath ) );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ARegisteredShortcutReportsAnUnusableInstallationAndCanBeRemoved( bool damageLauncher )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Windows serializes Startup shortcuts through the Shell Link COM object." );
        using var fixture = new StartupFixture( );
        var startup = fixture.Startup;
        startup.Enable( );

        if ( damageLauncher )
        {
            File.WriteAllBytes( fixture.Installation.Launcher, "invalid launcher"u8.ToArray( ) );
        }
        else
        {
            File.Delete( Path.Combine( fixture.Installation.Root, WindowsPreviewInstallation.PointerFile ) );
        }

        Assert.Equal( WindowsStartupRegistration.BrokenInstallation, startup.Status( ) );
        Assert.Equal( WindowsStartupRegistration.Absent, startup.Disable( ) );
        Assert.False( File.Exists( startup.ShortcutPath ) );
    }

    [Fact]
    public void PublicationPinsAPrivateStagingDirectoryUnderASharedParent( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Windows serializes Startup shortcuts through the Shell Link COM object." );
        using var fixture = new StartupFixture( );
        var startupDirectory = new DirectoryInfo( Path.GetDirectoryName( fixture.Startup.ShortcutPath )! );
        var parent = startupDirectory.Parent!;
        var access = parent.GetAccessControl( AccessControlSections.Access );
        access.AddAccessRule( new FileSystemAccessRule( new SecurityIdentifier( WellKnownSidType.BuiltinUsersSid, null ),
            FileSystemRights.Modify, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow ) );
        parent.SetAccessControl( access );

        string? stage = null;
        var files = FileOperations.Durable with
        {
            Move = ( source, destination, replace ) =>
            {
                stage = Path.GetDirectoryName( source )!;
                using ( var verified = new WindowsInstallTree( ).OpenPrivateDirectory( stage ) )
                {
                    Assert.Equal( parent.FullName, Path.GetDirectoryName( stage ), ignoreCase: true );
                }

                Assert.False( File.Exists( destination ) );
                Assert.Throws<IOException>( ( ) => Directory.Move( stage, Path.Combine( parent.FullName, "substituted-stage" ) ) );
                FileOperations.Durable.Move( source, destination, replace );
            }
        };

        var startup = new WindowsPreviewStartup( fixture.Installation, startupDirectory.FullName, files );
        Assert.Equal( WindowsStartupRegistration.Registered, startup.Enable( ) );
        Assert.NotNull( stage );
        Assert.False( Directory.Exists( stage ) );
        Assert.Equal( WindowsStartupRegistration.Registered, startup.Status( ) );
    }

    [Fact]
    public void RemovalFreesTheStartupNameWhileADeleteSharingReaderRemainsOpen( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Windows serializes Startup shortcuts through the Shell Link COM object." );
        using var fixture = new StartupFixture( );
        var startup = fixture.Startup;
        startup.Enable( );
        var original = File.ReadAllBytes( startup.ShortcutPath );
        using var reader = File.Open( startup.ShortcutPath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete );

        Assert.Equal( WindowsStartupRegistration.Absent, startup.Disable( ) );
        Assert.False( File.Exists( startup.ShortcutPath ) );
        Assert.Equal( WindowsStartupRegistration.Registered, startup.Enable( ) );

        var bytes = new byte[original.Length];
        reader.ReadExactly( bytes );
        Assert.Equal( original, bytes );
    }

    private static void AssertPreservedCollision( WindowsPreviewStartup startup, byte[] bytes )
    {
        File.WriteAllBytes( startup.ShortcutPath, bytes );

        Assert.Equal( WindowsStartupRegistration.Collision, startup.Status( ) );
        Assert.Throws<IOException>( ( ) => startup.Enable( ) );
        Assert.Throws<IOException>( ( ) => startup.Disable( ) );
        Assert.Equal( bytes, File.ReadAllBytes( startup.ShortcutPath ) );
    }

    private sealed class StartupFixture : IDisposable
    {
        private readonly WindowsPreviewInstallationTests.InstallationFixture _installation = new( );

        private readonly DirectoryInfo _temporary = Directory.CreateTempSubdirectory( "wayscriber-startup-shortcut-" );

        internal StartupFixture( )
        {
            Installation = _installation.Installation;
            Installation.Install( _installation.Bundle( "first" ) );
            Startup = new( Installation, _temporary.CreateSubdirectory( "Startup" ).FullName );
        }

        internal WindowsPreviewInstallation Installation { get; }

        internal WindowsPreviewStartup Startup { get; }

        internal void Upgrade( ) => Installation.Install( _installation.Bundle( "second" ) );

        public void Dispose( )
        {
            _temporary.Delete( recursive: true );
            _installation.Dispose( );
        }
    }
}
