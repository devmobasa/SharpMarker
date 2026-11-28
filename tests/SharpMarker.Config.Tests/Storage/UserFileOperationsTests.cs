using System.Security.AccessControl;
using System.Security.Principal;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

/// <summary>
/// A destination the user chose gets ordinary files, as a file picked in a save dialog does, while the profile's own files stay private.
/// </summary>
public sealed class UserFileOperationsTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-user-files-" );

    public void Dispose( ) => _root.Delete( recursive: true );

    [Fact]
    [System.Runtime.Versioning.UnsupportedOSPlatform( "windows" )]
    public void AUserFileTakesTheFoldersOrdinaryPermissionsAndAProfileFileStaysPrivate( )
    {
        Assert.SkipWhen( OperatingSystem.IsWindows( ), "Unix file modes show the permissions; the Windows export tests read the ACL." );
        var ordinary = Path.Combine( _root.FullName, "ordinary.pdf" );
        File.WriteAllBytes( ordinary, [1] );
        var exported = Path.Combine( _root.FullName, "exported.pdf" );
        var staged = FileOperations.TemporaryFor( exported );
        var profile = Path.Combine( _root.FullName, "settings.json" );

        FileOperations.UserFiles.WriteNewFile( staged, stream => stream.Write( [2] ) );
        FileOperations.UserFiles.Move( staged, exported, false );
        FileOperations.Durable.Publish( profile, new byte[] { 3 } );

        Assert.Equal( File.GetUnixFileMode( ordinary ), File.GetUnixFileMode( exported ) );
        Assert.Equal( UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode( profile ) );
        Assert.Equal( [exported, ordinary, profile], Directory.GetFiles( _root.FullName ).Order( StringComparer.Ordinal ) );
    }

    [Fact]
    public void AnEntryThatVanishedIsNeitherAFileNorAFolder( )
    {
        var file = Path.Combine( _root.FullName, "kept.png" );
        File.WriteAllBytes( file, [1] );
        var gone = Path.Combine( _root.FullName, "gone" );
        var files = FileOperations.UserFiles;

        Assert.True( files.IsRegularFile( file ) );
        Assert.True( files.IsDirectory( _root.FullName ) );
        Assert.All( new[] { gone, Path.Combine( gone, "inside.png" ) }, path =>
        {
            Assert.False( files.IsRegularFile( path ) );
            Assert.False( files.IsDirectory( path ) );
        } );
    }

    /// <summary>
    /// Only a regular file that was there when the save started is replaced in place; one gone by now, or a name that was free, gets a move
    /// that never replaces. Elsewhere the move is a rename.
    /// </summary>
    [Theory]
    [InlineData( true, true, true, "replace" )]
    [InlineData( true, true, false, "move" )]
    [InlineData( true, false, true, "move replacing" )]
    [InlineData( false, true, true, "move" )]
    [InlineData( false, true, false, "move" )]
    public void OnlyARegularFileThereWhenTheSaveStartedIsReplacedInPlace( bool replace, bool keepSecurity, bool existing, string expected )
    {
        var source = Path.Combine( _root.FullName, "staged" );
        var destination = Path.Combine( _root.FullName, "Review.pdf" );
        File.WriteAllBytes( source, [2] );
        if ( existing )
        {
            File.WriteAllBytes( destination, [1] );
        }

        var steps = new List<string>( );
        UserFileMove.Move( source, destination, replace, keepSecurity, ( _, _, _ ) => steps.Add( "replace" ),
            ( _, _, overwrite ) => steps.Add( overwrite ? "move replacing" : "move" ) );

        Assert.Equal( [expected], steps );
    }

    /// <summary>
    /// A file that another program puts at a name that was free when the save started, or at the name of a file that was there and has gone
    /// since, is never replaced or renamed over: it stays as it is, and the save fails as a conflict that names it.
    /// </summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AFileThatAppearsDuringTheSaveStaysAsItIsAndTheSaveFailsAsAConflict( bool replace )
    {
        var (source, destination) = Staged( existing: false );
        var steps = new List<string>( );

        var error = Record.Exception( ( ) => UserFileMove.Move( source, destination, replace, true, ( _, _, _ ) => steps.Add( "replace" ),
            ( staged, target, overwrite ) =>
            {
                steps.Add( overwrite ? "move replacing" : "move" );
                File.WriteAllBytes( target, [1] );
                File.Move( staged, target, overwrite );
            } ) );

        var conflict = Assert.IsType<IOException>( error );
        Assert.Contains( $"Another file appeared at {destination}", conflict.Message, StringComparison.Ordinal );
        Assert.IsType<IOException>( conflict.InnerException );
        Assert.Equal( ["move"], steps );
        Assert.Equal( new byte[] { 1 }, File.ReadAllBytes( destination ) );
        Assert.Equal( new byte[] { 2 }, File.ReadAllBytes( source ) );
    }

    [Fact]
    public void AReplacementKeepsTheReplacedFileBesideItUntilItIsDoneAndThenRemovesIt( )
    {
        var (source, destination) = Staged( existing: true );
        var backups = new List<string>( );

        UserFileMove.Move( source, destination, true, true, ( staged, target, backup ) =>
        {
            Assert.Equal( _root.FullName, Path.GetDirectoryName( backup ) );
            Assert.False( File.Exists( backup ) );
            backups.Add( backup );
            Replace( staged, target, backup );
            Assert.Equal( new byte[] { 1 }, File.ReadAllBytes( backup ) );
        }, NoMove );

        Assert.Single( backups );
        Assert.Equal( new byte[] { 2 }, File.ReadAllBytes( destination ) );
        Assert.Equal( [destination], Directory.GetFiles( _root.FullName ) );
    }

    /// <summary>
    /// ReplaceFile documents a failure, ERROR_UNABLE_TO_MOVE_REPLACEMENT_2, after which the replaced file is left under the backup name and its
    /// own name is empty. The original goes back to its name and the failure is reported; the staged file stays for the caller to remove.
    /// </summary>
    [Fact]
    public void AReplacementThatLeavesTheOriginalUnderTheBackupNamePutsItBackAndReportsTheFailure( )
    {
        var (source, destination) = Staged( existing: true );
        var failure = new IOException( "The replacement file could not be moved.", ReplaceFileError( UnableToMoveReplacement2 ) );

        var error = Record.Exception( ( ) => UserFileMove.Move( source, destination, true, true, ( _, target, backup ) =>
        {
            File.Move( target, backup );
            throw failure;
        }, File.Move ) );

        Assert.Same( failure, error );
        Assert.Equal( new byte[] { 1 }, File.ReadAllBytes( destination ) );
        Assert.Equal( new byte[] { 2 }, File.ReadAllBytes( source ) );
        Assert.Equal( [destination, source], Directory.GetFiles( _root.FullName ).Order( StringComparer.Ordinal ) );
    }

    /// <summary>When another file took the original's name meanwhile, the original stays under the backup name and the failure says where.</summary>
    [Fact]
    public void AnOriginalThatCannotGoBackToItsNameStaysBesideItAndTheFailureNamesIt( )
    {
        var (source, destination) = Staged( existing: true );
        var kept = "";

        var error = Record.Exception( ( ) => UserFileMove.Move( source, destination, true, true, ( _, target, backup ) =>
        {
            kept = backup;
            File.Move( target, backup );
            File.WriteAllBytes( target, [3] );
            throw new IOException( "The replacement file could not be moved.", ReplaceFileError( UnableToMoveReplacement2 ) );
        }, File.Move ) );

        Assert.Contains( kept, Assert.IsType<IOException>( error ).Message, StringComparison.Ordinal );
        Assert.Equal( new byte[] { 1 }, File.ReadAllBytes( kept ) );
        Assert.Equal( new byte[] { 3 }, File.ReadAllBytes( destination ) );
    }

    /// <summary>
    /// Failures that leave both names as they were, such as ERROR_UNABLE_TO_MOVE_REPLACEMENT with a backup named, a read-only destination or
    /// access rules that cannot be merged, are reported as they are: nothing is renamed over the destination instead.
    /// </summary>
    [Theory]
    [InlineData( UnableToMoveReplacement )]
    [InlineData( UnableToRemoveReplaced )]
    [InlineData( AccessDenied )]
    public void AReplacementThatLeavesBothNamesIsReportedAndNothingIsRenamedOverTheDestination( int code )
    {
        var (source, destination) = Staged( existing: true );
        Exception failure = code == AccessDenied
            ? new UnauthorizedAccessException( "The destination is read-only." )
            : new IOException( "The replacement failed.", ReplaceFileError( code ) );

        var error = Record.Exception( ( ) => UserFileMove.Move( source, destination, true, true, ( _, _, _ ) => throw failure, NoMove ) );

        Assert.Same( failure, error );
        Assert.Equal( new byte[] { 1 }, File.ReadAllBytes( destination ) );
        Assert.Equal( new byte[] { 2 }, File.ReadAllBytes( source ) );
    }

    /// <summary>A destination deleted before the replacement touched it leaves nothing to keep; its name gets a new file only if still free.</summary>
    [Fact]
    public void AReplacementWhoseDestinationWasDeletedMeanwhilePublishesWithoutReplacing( )
    {
        var (source, destination) = Staged( existing: true );
        var steps = new List<string>( );

        UserFileMove.Move( source, destination, true, true, ( _, target, _ ) =>
        {
            File.Delete( target );
            throw new FileNotFoundException( "The replaced file is gone." );
        }, ( staged, target, overwrite ) =>
        {
            steps.Add( overwrite ? "move replacing" : "move" );
            File.Move( staged, target, overwrite );
        } );

        Assert.Equal( ["move"], steps );
        Assert.Equal( new byte[] { 2 }, File.ReadAllBytes( destination ) );
        Assert.False( File.Exists( source ) );
    }

    /// <summary>
    /// A folder or a link at a destination the save would replace is refused, never replaced in place or renamed over, since its type can
    /// change between a check and the move; the entry and what a link points to stay as they were.
    /// </summary>
    [Fact]
    public void AFolderOrALinkAtTheDestinationIsRefusedAndStaysAsItWas( )
    {
        var source = Path.Combine( _root.FullName, "staged" );
        File.WriteAllBytes( source, [2] );
        var target = Path.Combine( _root.FullName, "Review.pdf" );
        File.WriteAllBytes( target, [1] );
        var entries = new List<string> { Directory.CreateDirectory( Path.Combine( _root.FullName, "folder" ) ).FullName };
        if ( !OperatingSystem.IsWindows( ) )
        {
            // Windows grants symbolic links only with developer mode or an administrator's privilege.
            entries.Add( File.CreateSymbolicLink( Path.Combine( _root.FullName, "link.pdf" ), target ).FullName );
        }

        foreach ( var entry in entries )
        {
            var error = Record.Exception( ( ) => UserFileMove.Move( source, entry, true, true, ( _, _, _ ) => Assert.Fail( "Nothing is replaced." ),
                NoMove ) );

            Assert.Contains( $"{entry} is not a regular file", Assert.IsType<IOException>( error ).Message, StringComparison.Ordinal );
            Assert.True( Path.Exists( entry ) );
        }

        Assert.Equal( new byte[] { 1 }, File.ReadAllBytes( target ) );
        Assert.Equal( new byte[] { 2 }, File.ReadAllBytes( source ) );
    }

    [Fact]
    public void AWindowsReplacementKeepsTheReplacedFilesProtectedAccessRulesAndANewFileInheritsTheFolders( )
    {
        if ( !OperatingSystem.IsWindows( ) )
        {
            Assert.Skip( "Windows keeps the access rules of a file that an export replaces." );

            return;
        }

        var review = Path.Combine( _root.FullName, "Review.pdf" );
        File.WriteAllBytes( review, [1] );
        var restricted = new FileSecurity( );
        restricted.SetAccessRuleProtection( isProtected: true, preserveInheritance: false );
        restricted.AddAccessRule( new FileSystemAccessRule( WindowsIdentity.GetCurrent( ).User!, FileSystemRights.FullControl,
            AccessControlType.Allow ) );
        new FileInfo( review ).SetAccessControl( restricted );
        var kept = AccessRules( review );
        var fresh = Path.Combine( _root.FullName, "Fresh.pdf" );

        foreach ( var path in new[] { review, fresh } )
        {
            var staged = FileOperations.TemporaryFor( path );
            FileOperations.UserFiles.WriteNewFile( staged, stream => stream.Write( [2] ) );
            FileOperations.UserFiles.Move( staged, path, true );
        }

        var replaced = new FileInfo( review ).GetAccessControl( AccessControlSections.Access );
        Assert.Equal( new byte[] { 2 }, File.ReadAllBytes( review ) );
        Assert.True( replaced.AreAccessRulesProtected );
        Assert.Equal( kept, AccessRules( review ) );
        Assert.False( new FileInfo( fresh ).GetAccessControl( ).AreAccessRulesProtected );
        Assert.Equal( [fresh, review], Directory.GetFiles( _root.FullName ).Order( StringComparer.Ordinal ) );
    }

    /// <summary>A staged file with the new contents and its destination, which holds the old contents when <paramref name="existing"/>.</summary>
    private (string Source, string Destination) Staged( bool existing )
    {
        var source = Path.Combine( _root.FullName, "staged" );
        var destination = Path.Combine( _root.FullName, "Review.pdf" );
        File.WriteAllBytes( source, [2] );
        if ( existing )
        {
            File.WriteAllBytes( destination, [1] );
        }

        return (source, destination);
    }

    /// <summary>What a successful ReplaceFile does with a backup named: the replaced file takes the backup name, the replacement its name.</summary>
    private static void Replace( string source, string destination, string backup )
    {
        File.Move( destination, backup );
        File.Move( source, destination );
    }

    private static void NoMove( string source, string destination, bool overwrite ) => Assert.Fail( $"Nothing is moved to {destination}." );

    /// <summary>The HRESULT .NET gives the exception for a Win32 error, as File.Replace throws it.</summary>
    private static int ReplaceFileError( int code ) => unchecked(( int ) 0x80070000) | code;

    private const int AccessDenied = 5;

    private const int UnableToRemoveReplaced = 1175;

    private const int UnableToMoveReplacement = 1176;

    private const int UnableToMoveReplacement2 = 1177;

    [System.Runtime.Versioning.SupportedOSPlatform( "windows" )]
    private static string[] AccessRules( string path ) => new FileInfo( path )
        .GetAccessControl( AccessControlSections.Access )
        .GetAccessRules( includeExplicit: true, includeInherited: true, typeof( SecurityIdentifier ) )
        .Cast<FileSystemAccessRule>( )
        .Select( rule => $"{rule.IdentityReference} {rule.AccessControlType} {rule.FileSystemRights} {rule.IsInherited}" )
        .ToArray( );
}
