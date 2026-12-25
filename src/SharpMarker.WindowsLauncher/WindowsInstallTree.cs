using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Foundation;

namespace SharpMarker.WindowsLauncher;

/// <summary>Admits executable material owned and writable only by the installing user or Windows administrators.</summary>
[SupportedOSPlatform( OsPlatformNames.Windows )]
internal sealed partial class WindowsInstallTree
{
    private readonly SecurityIdentifier _user;

    internal WindowsInstallTree( )
    {
        using var identity = WindowsIdentity.GetCurrent( );
        var user = identity.User;
        if ( user is null )
        {
            throw new UnauthorizedAccessException( "The Windows installation user is unavailable." );
        }

        _user = user;
    }

    internal SafeFileHandle OpenPrivateDirectory( string path )
    {
        var pin = NativeFiles.OpenDirectory( path );
        try
        {
            RequirePrivate( new DirectoryInfo( path ).GetAccessControl( AccessAndOwner ), path );
            return pin;
        }
        catch
        {
            pin.Dispose( );
            throw;
        }
    }

    internal void RequirePrivateFile( string path )
    {
        using var pin = NativeFiles.OpenRegular( path );
        RequirePrivate( new FileInfo( path ).GetAccessControl( AccessAndOwner ), path );
    }

    private void RequirePrivate( FileSystemSecurity security, string path )
    {
        var owner = security.GetOwner( typeof( SecurityIdentifier ) );
        var access = security.GetAccessRules( includeExplicit: true, includeInherited: true, typeof( SecurityIdentifier ) );
        if ( owner is not SecurityIdentifier sid || !Trusted( sid ) || access.Count == 0 ||
             access.OfType<FileSystemAccessRule>( ).Any( rule => rule.AccessControlType == AccessControlType.Allow &&
                 (rule.FileSystemRights & WriteRights) != 0 && (rule.IdentityReference is not SecurityIdentifier trustee || !Trusted( trustee )) ) )
        {
            throw new UnauthorizedAccessException( $"{BuildInfo.ProductName} installation storage must be private to the current user: {path}" );
        }
    }

    private bool Trusted( SecurityIdentifier sid ) => sid == _user || sid.IsWellKnown( WellKnownSidType.LocalSystemSid ) ||
        sid.IsWellKnown( WellKnownSidType.BuiltinAdministratorsSid );

    internal static void CreateVersion( string path )
    {
        if ( !CreateDirectory( ExtendedPath + path, 0 ) )
        {
            throw new IOException( $"Cannot reserve a new {BuildInfo.ProductName} version directory: {path}",
                new Win32Exception( Marshal.GetLastPInvokeError( ) ) );
        }
    }

    internal static DirectoryIdentity Identity( SafeFileHandle directory )
    {
        if ( !GetDirectoryIdentity( directory, FileIdInfo, out var id, Marshal.SizeOf<DirectoryIdentity>( ) ) )
        {
            throw new IOException( $"Cannot identify the staged {BuildInfo.ProductName} directory.", new Win32Exception( Marshal.GetLastPInvokeError( ) ) );
        }

        return id;
    }

    [StructLayout( LayoutKind.Sequential )]
    internal readonly record struct DirectoryIdentity( ulong Volume, ulong Low, ulong High );

    private const AccessControlSections AccessAndOwner = AccessControlSections.Access | AccessControlSections.Owner;

    private const FileSystemRights WriteRights = FileSystemRights.Write | FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles |
        FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;

    private const string ExtendedPath = @"\\?\";

    private const int FileIdInfo = 18;

    [LibraryImport( "kernel32.dll", EntryPoint = "CreateDirectoryW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true )]
    [return: MarshalAs( UnmanagedType.Bool )]
    private static partial bool CreateDirectory( string path, nint attributes );

    [LibraryImport( "kernel32.dll", EntryPoint = "GetFileInformationByHandleEx", SetLastError = true )]
    [return: MarshalAs( UnmanagedType.Bool )]
    private static partial bool GetDirectoryIdentity( SafeFileHandle directory, int kind, out DirectoryIdentity identity, int size );
}
