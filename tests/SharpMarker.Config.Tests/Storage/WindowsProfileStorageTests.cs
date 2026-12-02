using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

public sealed class WindowsProfileStorageTests
{
    [Fact]
    [Trait( "Category", "Windows" )]
    [SupportedOSPlatform( "windows" )]
    public void ADirectoryPinPreventsRenameUntilReleased( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new WindowsTestProfile( );
        var profile = Directory.CreateDirectory( Path.Combine( directory.Paths.StateDirectory, "profile" ) ).FullName;
        var moved = profile + "-moved";
        using ( WindowsPrivateStorage.PinOrCreateSettingsDirectory( profile ) )
        {
            Assert.ThrowsAny<IOException>( ( ) => Directory.Move( profile, moved ) );
        }

        Directory.Move( profile, moved );
        Assert.True( Directory.Exists( moved ) );
    }

    [Fact]
    [Trait( "Category", "Windows" )]
    [SupportedOSPlatform( "windows" )]
    public void WindowsStorageRejectsCaseSensitiveDirectoriesAndTheirDescendants( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new WindowsTestProfile( );
        var path = Directory.CreateDirectory( Path.Combine( directory.Paths.StateDirectory, "CaseSensitive" ) ).FullName;
        using ( var handle = OpenCaseSensitivityHandle( path, FileWriteAttributes, ShareAll, 0, OpenExisting, BackupSemantics, 0 ) )
        {
            Assert.False( handle.IsInvalid );
            var flags = 1u;
            Assert.SkipUnless( SetFileInformationByHandle( handle, FileCaseSensitiveInfo, ref flags, sizeof( uint ) ),
                "This Windows account cannot enable case sensitivity on the temporary test directory." );
        }

        var sameCaseAsSupplied = Path.Combine( path, "Work.wayscriber" );
        var otherCase = Path.Combine( path, "work.wayscriber" );
        File.WriteAllText( sameCaseAsSupplied, "first" );
        File.WriteAllText( otherCase, "second" );
        Assert.Equal( "first", File.ReadAllText( sameCaseAsSupplied ) );
        Assert.Equal( "second", File.ReadAllText( otherCase ) );
        Assert.Contains( "case-sensitive", Assert.Throws<IOException>( ( ) => NativeFiles.ResolvePath( sameCaseAsSupplied ) ).Message );
        Assert.Contains( "case-sensitive", Assert.Throws<IOException>( ( ) => NativeFiles.ResolvePath( otherCase ) ).Message );
    }

    [Fact]
    [Trait( "Category", "Windows" )]
    [SupportedOSPlatform( "windows" )]
    public void AReadThatChangesSizeIsReportedAsAConflict( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new WindowsTestProfile( );
        File.WriteAllText( directory.Paths.Config, "{}" );
        var store = new ConfigurationStore( directory.Paths, files: FileOperations.Durable with
        {
            ReadRegular = ( _, _ ) => throw new StorageReadChangedException( "File changed size." )
        } );

        Assert.Equal( SettingsError.Conflict, store.Load( ).FileIssue?.Error );
    }

    [Fact]
    [Trait( "Category", "Windows" )]
    [SupportedOSPlatform( "windows" )]
    public void FirstSaveRefusesAFileCreatedDuringPublication( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new WindowsTestProfile( );
        var paths = directory.Paths;
        var durable = FileOperations.Durable;
        var appeared = ConfigurationStore.Format( new( ) { Toolbar = new( ) { Scale = 1.5f } } );
        var store = new ConfigurationStore( paths, files: durable with
        {
            Move = ( source, target, replace ) =>
            {
                File.WriteAllText( target, appeared );
                durable.Move( source, target, replace );
            }
        } );

        var initial = store.Load( );
        var saved = store.Save( initial.Config with { Toolbar = new( ) { Scale = 1.25f } }, initial.Version );

        Assert.Equal( SettingsError.Conflict, saved.Error );
        Assert.Equal( appeared, File.ReadAllText( paths.Config ) );
        Assert.Empty( Directory.GetFiles( paths.StateDirectory, "*.tmp-*" ) );
    }

    [Fact]
    [Trait( "Category", "Windows" )]
    [SupportedOSPlatform( "windows" )]
    public void SecondSaveBacksUpPreviousBytesAndRejectsAStaleEditor( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new WindowsTestProfile( );
        var store = new ConfigurationStore( directory.Paths );
        var initial = store.Load( );
        var first = initial.Config with { Toolbar = new( ) { Scale = 1.25f } };
        Assert.True( store.Save( first, initial.Version ).Success );
        var bytes = File.ReadAllBytes( directory.Paths.Config );
        var other = new ConfigurationStore( directory.Paths );
        var stale = other.Load( );
        var next = first with { Toolbar = new( ) { Scale = 1.5f } };

        Assert.True( store.Save( next ).Success );
        Assert.Equal( SettingsError.Conflict, other.Save( first, stale.Version ).Error );
        Assert.Equal( next.Toolbar.Scale, other.Load( ).Config.Toolbar.Scale );
        var backup = Assert.Single( Directory.GetFiles( directory.Paths.StateDirectory, "config.json.*.bak" ) );
        Assert.Equal( bytes, File.ReadAllBytes( backup ) );
    }

    [Fact]
    [Trait( "Category", "Windows" )]
    [SupportedOSPlatform( "windows" )]
    public void ReplacementChecksForAnExternalEditAfterStaging( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new WindowsTestProfile( );
        var paths = directory.Paths;
        var durable = FileOperations.Durable;
        var external = ConfigurationStore.Format( new( ) { Toolbar = new( ) { Scale = 1.5f } } );
        File.WriteAllText( paths.Config, ConfigurationStore.Format( new( ) ) );
        var store = new ConfigurationStore( paths, files: durable with
        {
            WriteNewFile = ( path, write ) =>
            {
                durable.WriteNewFile( path, write );
                if ( path.Contains( ".tmp-", StringComparison.Ordinal ) )
                {
                    File.WriteAllText( paths.Config, external );
                }
            }
        } );
        var observed = store.Load( );

        var result = store.Save( observed.Config with { Toolbar = new( ) { Scale = 1.25f } }, observed.Version );

        Assert.Equal( SettingsError.Conflict, result.Error );
        Assert.Equal( external, File.ReadAllText( paths.Config ) );
    }

    [Fact]
    [Trait( "Category", "Windows" )]
    [SupportedOSPlatform( "windows" )]
    public void ReplacementRetainsThePreviousAclAndItsBackupStartsPrivate( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new WindowsTestProfile( );
        var paths = directory.Paths;
        var store = new ConfigurationStore( paths );
        Assert.True( store.Save( new( ) ).Success );
        var file = new FileInfo( paths.Config );
        var acl = file.GetAccessControl( AccessControlSections.Access );
        var world = new SecurityIdentifier( WellKnownSidType.WorldSid, null );
        acl.AddAccessRule( new FileSystemAccessRule( world, FileSystemRights.Read, AccessControlType.Allow ) );
        file.SetAccessControl( acl );

        var observed = store.Load( );
        Assert.True( store.Save( observed.Config with { Toolbar = new( ) { Scale = 1.25f } }, observed.Version ).Success );

        Assert.Contains( world, FileRuleIdentities( file ) );
        var backup = new FileInfo( Assert.Single( Directory.GetFiles( paths.StateDirectory, "config.json.*.bak" ) ) );
        Assert.DoesNotContain( world, FileRuleIdentities( backup ) );
    }

    private const uint FileWriteAttributes = 0x100;

    private const uint ShareAll = 7;

    private const uint OpenExisting = 3;

    private const uint BackupSemantics = 0x02000000;

    private const int FileCaseSensitiveInfo = 23;

    [DllImport( "kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, ExactSpelling = true )]
    private static extern SafeFileHandle OpenCaseSensitivityHandle( string path, uint access, uint share, nint security,
        uint mode, uint flags, nint template );

    [DllImport( "kernel32.dll" )]
    [return: MarshalAs( UnmanagedType.Bool )]
    private static extern bool SetFileInformationByHandle( SafeFileHandle handle, int info, ref uint flags, uint size );

    [System.Runtime.Versioning.SupportedOSPlatform( "windows" )]
    private static IEnumerable<IdentityReference> FileRuleIdentities( FileInfo file ) =>
        file.GetAccessControl( AccessControlSections.Access ).GetAccessRules( true, true, typeof( SecurityIdentifier ) )
            .OfType<FileSystemAccessRule>( ).Select( rule => rule.IdentityReference );

    private sealed class WindowsTestProfile : IDisposable
    {
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory( "sharpmarker profile " );

        internal AppPaths Paths => AppPaths.ForProfile( _directory.FullName );

        public void Dispose( ) => _directory.Delete( recursive: true );
    }
}
