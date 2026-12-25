using System.Security.AccessControl;
using System.Security.Principal;
using SharpMarker.Foundation;

namespace SharpMarker.Config.Storage;

/// <summary>
/// Creates Windows storage directories and private files. A missing directory is created under its pinned parent; the profile directory
/// and private files grant access to the current user, SYSTEM and Administrators alone.
/// </summary>
internal static class WindowsPrivateStorage
{
    internal static IDisposable PinProfile( string path )
    {
        var full = Path.TrimEndingDirectorySeparator( WindowsPathAdmission.PathOnLocalDisk( path ) );
        RequireDedicatedFolder( full );
        var pins = PinOrCreateDirectory( full, privateLeaf: true );
        try
        {
            if ( OperatingSystem.IsWindows( ) )
            {
                RequirePrivateProfile( full );
            }

            return pins;
        }
        catch
        {
            pins.Dispose( );
            throw;
        }
    }

    /// <summary>Refuses a drive root, which the whole drive shares, where a private folder must be dedicated to its one use.</summary>
    internal static void RequireDedicatedFolder( string path )
    {
        if ( Path.GetDirectoryName( Path.TrimEndingDirectorySeparator( path ) ) is null )
        {
            throw new IOException( "This path must be a dedicated folder, not a drive root." );
        }
    }

    [System.Runtime.Versioning.SupportedOSPlatform( OsPlatformNames.Windows )]
    private static void RequirePrivateProfile( string path )
    {
        const FileSystemRights WriteRights = FileSystemRights.Write | FileSystemRights.Delete |
            FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;
        using var identity = WindowsIdentity.GetCurrent( );
        var rules = new DirectoryInfo( path ).GetAccessControl( AccessControlSections.Access )
            .GetAccessRules( includeExplicit: true, includeInherited: true, typeof( SecurityIdentifier ) );
        if ( rules.Count == 0 || rules.OfType<FileSystemAccessRule>( ).Any( rule =>
                 rule.AccessControlType == AccessControlType.Allow && (rule.FileSystemRights & WriteRights) != 0 &&
                 rule.IdentityReference is SecurityIdentifier sid && sid != identity.User &&
                 !sid.IsWellKnown( WellKnownSidType.LocalSystemSid ) && !sid.IsWellKnown( WellKnownSidType.BuiltinAdministratorsSid ) ) )
        {
            throw new UnauthorizedAccessException( "This folder must not grant write access to other users." );
        }
    }

    internal static IDisposable PinOrCreateSettingsDirectory( string path ) => PinOrCreateDirectory( WindowsPathAdmission.PathOnLocalDisk( path ) );

    private static IDisposable PinOrCreateDirectory( string path, bool privateLeaf = false )
    {
        try
        {
            return WindowsStorage.PinDirectory( path );
        }
        catch ( IOException error ) when ( error is FileNotFoundException or DirectoryNotFoundException )
        {
            var parent = Path.GetDirectoryName( path );
            if ( parent is null )
            {
                throw;
            }

            using var pinned = PinOrCreateDirectory( parent );
            if ( privateLeaf && OperatingSystem.IsWindows( ) )
            {
                CreatePrivateDirectory( path );
            }
            else
            {
                Directory.CreateDirectory( path );
            }

            return WindowsStorage.PinDirectory( path );
        }
    }

    [System.Runtime.Versioning.SupportedOSPlatform( OsPlatformNames.Windows )]
    internal static void CreatePrivateDirectory( string path )
    {
        using var identity = WindowsIdentity.GetCurrent( );
        var security = new DirectorySecurity( );
        security.SetAccessRuleProtection( isProtected: true, preserveInheritance: false );
        foreach ( var sid in new[] { identity.User!, new SecurityIdentifier( WellKnownSidType.LocalSystemSid, null ),
                     new SecurityIdentifier( WellKnownSidType.BuiltinAdministratorsSid, null ) } )
        {
            security.AddAccessRule( new FileSystemAccessRule( sid, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow ) );
        }

        new DirectoryInfo( path ).Create( security );
    }

    [System.Runtime.Versioning.SupportedOSPlatform( OsPlatformNames.Windows )]
    internal static FileStream CreatePrivateFile( string path, FileShare share = FileShare.None )
    {
        using var identity = WindowsIdentity.GetCurrent( );
        var security = new FileSecurity( );
        security.SetAccessRuleProtection( isProtected: true, preserveInheritance: false );
        foreach ( var sid in new[] { identity.User!, new SecurityIdentifier( WellKnownSidType.LocalSystemSid, null ),
                     new SecurityIdentifier( WellKnownSidType.BuiltinAdministratorsSid, null ) } )
        {
            security.AddAccessRule( new FileSystemAccessRule( sid, FileSystemRights.FullControl, AccessControlType.Allow ) );
        }

        return new FileInfo( path ).Create( FileMode.CreateNew, FileSystemRights.Write, share, 4096, FileOptions.None, security );
    }
}
