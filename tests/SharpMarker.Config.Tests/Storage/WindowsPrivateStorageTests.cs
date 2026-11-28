using System.Security.AccessControl;
using System.Security.Principal;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

/// <summary>
/// Profiles, installations and the Startup shortcut's staging folder share the private folder checks, so their refusals state the
/// folder's requirement alone.
/// </summary>
public sealed class WindowsPrivateStorageTests
{
    [Fact]
    public void ADriveRootIsRefusedWithoutNamingSettings( )
    {
        var root = Path.GetPathRoot( Path.GetTempPath( ) )!;

        var error = Assert.Throws<IOException>( ( ) => WindowsPrivateStorage.RequireDedicatedFolder( root ) );

        Assert.Equal( "This path must be a dedicated folder, not a drive root.", error.Message );
        WindowsPrivateStorage.RequireDedicatedFolder( Path.Combine( root, "Wayscriber" ) );
    }

    [Fact]
    public void AFolderThatOtherUsersCanChangeIsRefusedWithoutNamingTheProfile( )
    {
        if ( !OperatingSystem.IsWindows( ) )
        {
            Assert.Skip( "Windows reads the folder's access rules." );

            return;
        }

        var folder = Directory.CreateTempSubdirectory( "sharpmarker shared " );
        try
        {
            var access = folder.GetAccessControl( AccessControlSections.Access );
            access.AddAccessRule( new FileSystemAccessRule( new SecurityIdentifier( WellKnownSidType.WorldSid, null ), FileSystemRights.Write,
                AccessControlType.Allow ) );
            folder.SetAccessControl( access );

            var error = Assert.Throws<UnauthorizedAccessException>( ( ) => NativeFiles.PinWindowsProfile( folder.FullName ) );

            Assert.Equal( "This folder must not grant write access to other users.", error.Message );
        }
        finally
        {
            folder.Delete( recursive: true );
        }
    }
}
