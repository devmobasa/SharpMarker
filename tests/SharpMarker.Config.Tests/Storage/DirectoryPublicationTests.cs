using System.Runtime.Versioning;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

public sealed class DirectoryPublicationTests : IDisposable
{
    private const int UnsupportedFlags = 22;

    private const int IoFailure = 5;

    private readonly string _root = Directory.CreateTempSubdirectory( "sm-directory-publication-" ).FullName;

    [Theory]
    [InlineData( 22, false )]
    [InlineData( 38, false )]
    [InlineData( 95, false )]
    [InlineData( 22, true )]
    [InlineData( 38, true )]
    [InlineData( 95, true )]
    [Trait( "Category", "Linux" )]
    public void UnsupportedDirectoryFlagsPublishEveryFileWithOrWithoutFileFlagSupport( int unsupported, bool filesAlsoUnsupported )
    {
        var source = Stage( );
        var destination = Path.Combine( _root, "published" );

        int Rename( string from, string to ) => from == source || filesAlsoUnsupported
            ? unsupported
            : NativeFiles.RenameWithoutReplacing( from, to );

        Assert.True( NativeFiles.TryMoveDirectoryNoReplace( source, destination, Rename ) );
        Assert.False( Directory.Exists( source ) );
        Assert.Equal( ["a.txt", "b.txt"], Directory.GetFiles( destination ).Select( Path.GetFileName ).Order( ) );
        Assert.Equal( "first", File.ReadAllText( Path.Combine( destination, "a.txt" ) ) );
        Assert.Equal( "second", File.ReadAllText( Path.Combine( destination, "b.txt" ) ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "Linux" )]
    public void UnsupportedFlagsLeaveExistingFoldersIntactAndAllowTheNextSuffix( bool occupied )
    {
        var source = Stage( );
        var destination = Path.Combine( _root, "published" );
        Directory.CreateDirectory( destination );
        if ( occupied )
        {
            File.WriteAllText( Path.Combine( destination, "a.txt" ), "keep" );
        }

        Assert.False( NativeFiles.TryMoveDirectoryNoReplace( source, destination, ( _, _ ) => UnsupportedFlags ) );
        Assert.Equal( occupied ? ["a.txt"] : [], Directory.GetFiles( destination ).Select( Path.GetFileName ) );
        if ( occupied )
        {
            Assert.Equal( "keep", File.ReadAllText( Path.Combine( destination, "a.txt" ) ) );
        }

        Assert.Equal( 2, Directory.GetFiles( source ).Length );
        var next = destination + "_1";
        Assert.True( NativeFiles.TryMoveDirectoryNoReplace( source, next, ( _, _ ) => UnsupportedFlags ) );
        Assert.Equal( "first", File.ReadAllText( Path.Combine( next, "a.txt" ) ) );
        Assert.Equal( "second", File.ReadAllText( Path.Combine( next, "b.txt" ) ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "Linux" )]
    public void MidMoveFailureRemovesOnlyPublishedFilesAndKeepsForeignEntries( bool foreignEntry )
    {
        var source = Stage( );
        var destination = Path.Combine( _root, "published" );
        var files = 0;

        int Rename( string from, string to )
        {
            if ( from == source )
            {
                return UnsupportedFlags;
            }

            files++;
            if ( files == 2 )
            {
                if ( foreignEntry )
                {
                    File.WriteAllText( Path.Combine( destination, "foreign.txt" ), "keep" );
                }

                return IoFailure;
            }

            return UnsupportedFlags;
        }

        var error = Assert.ThrowsAny<IOException>( ( ) => NativeFiles.TryMoveDirectoryNoReplace( source, destination, Rename ) );
        Assert.Equal( 2, files );
        Assert.Equal( foreignEntry, Directory.Exists( destination ) );
        if ( foreignEntry )
        {
            Assert.Equal( ["foreign.txt"], Directory.GetFiles( destination ).Select( Path.GetFileName ) );
            Assert.Equal( "keep", File.ReadAllText( Path.Combine( destination, "foreign.txt" ) ) );
            Assert.Contains( destination, error.Message );
            AssertCleanupFailure( error, destination, 5 );
        }
        else
        {
            Assert.IsType<IOException>( error );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "Linux" )]
    public void ExclusiveReservationNeverReplacesAFileOrDanglingLink( bool link )
    {
        var source = Stage( );
        var destination = Path.Combine( _root, "published" );
        if ( link )
        {
            File.CreateSymbolicLink( destination, Path.Combine( _root, "missing" ) );
        }
        else
        {
            File.WriteAllText( destination, "keep" );
        }

        Assert.False( NativeFiles.TryMoveDirectoryNoReplace( source, destination, ( _, _ ) => UnsupportedFlags ) );
        Assert.Equal( 2, Directory.GetFiles( source ).Length );
        if ( link )
        {
            Assert.Equal( Path.Combine( _root, "missing" ), new FileInfo( destination ).LinkTarget );
        }
        else
        {
            Assert.Equal( "keep", File.ReadAllText( destination ) );
        }
    }

    [Theory]
    [InlineData( 5 )]
    [InlineData( 13 )]
    [InlineData( 18 )]
    [Trait( "Category", "Linux" )]
    public void OtherRenameErrorsFailWithoutReservingAFolder( int error )
    {
        var source = Stage( );
        var destination = Path.Combine( _root, "published" );
        var attempts = 0;

        int Rename( string _, string __ )
        {
            attempts++;

            return error;
        }

        var failure = Assert.Throws<IOException>( ( ) => NativeFiles.TryMoveDirectoryNoReplace( source, destination, Rename ) );
        Assert.Equal( error, failure.HResult );
        Assert.Equal( 1, attempts );
        Assert.False( Directory.Exists( destination ) );
        Assert.Equal( 2, Directory.GetFiles( source ).Length );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void AFileCreatedDuringPublicationIsNeitherReplacedNorRemoved( )
    {
        var source = Stage( );
        var destination = Path.Combine( _root, "published" );
        string? collision = null;

        int Rename( string from, string to )
        {
            if ( from != source && collision is null )
            {
                collision = to;
                File.WriteAllText( collision, "keep" );
            }

            return UnsupportedFlags;
        }

        var error = Assert.ThrowsAny<IOException>( ( ) => NativeFiles.TryMoveDirectoryNoReplace( source, destination, Rename ) );
        Assert.NotNull( collision );
        Assert.Equal( "keep", File.ReadAllText( collision ) );
        Assert.Single( Directory.GetFiles( destination ) );
        Assert.Equal( 2, Directory.GetFiles( source ).Length );
        Assert.Contains( destination, error.Message );
        AssertCleanupFailure( error, destination, 17 );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void RollbackKeepsAReplacementForAnExportedFile( )
    {
        var source = Stage( );
        var destination = Path.Combine( _root, "published" );
        string? firstPublished = null;

        int Rename( string from, string to )
        {
            if ( from == source )
            {
                return UnsupportedFlags;
            }

            if ( firstPublished is null )
            {
                firstPublished = to;

                return UnsupportedFlags;
            }

            // Keep the original inode alive so the replacement cannot reuse its identity.
            File.Move( firstPublished, Path.Combine( _root, "retained.txt" ) );
            File.WriteAllText( firstPublished, "keep" );

            return IoFailure;
        }

        var error = Assert.ThrowsAny<IOException>( ( ) => NativeFiles.TryMoveDirectoryNoReplace( source, destination, Rename ) );
        Assert.NotNull( firstPublished );
        Assert.Equal( "keep", File.ReadAllText( firstPublished ) );
        Assert.Single( Directory.GetFiles( destination ) );
        Assert.Contains( destination, error.Message );
        AssertCleanupFailure( error, destination, 5 );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void NativeCollisionStillReturnsFalseWithoutFallback( )
    {
        var source = Stage( );
        var destination = Path.Combine( _root, "published" );
        Assert.False( NativeFiles.TryMoveDirectoryNoReplace( source, destination, ( _, _ ) => 17 ) );
        Assert.False( Directory.Exists( destination ) );
        Assert.Equal( 2, Directory.GetFiles( source ).Length );
    }

    [Fact]
    [SupportedOSPlatform( "linux" )]
    [Trait( "Category", "Unix" )]
    public void FailedSourceUnlinkRollsBackTheNewLinkAndKeepsTheSource( )
    {
        var source = Stage( );
        var destination = Path.Combine( _root, "published" );

        int Rename( string from, string _ )
        {
            if ( from != source )
            {
                File.SetUnixFileMode( source, UnixFileMode.UserRead | UnixFileMode.UserExecute );
            }

            return UnsupportedFlags;
        }

        try
        {
            Assert.Throws<IOException>( ( ) => NativeFiles.TryMoveDirectoryNoReplace( source, destination, Rename ) );
            Assert.False( Directory.Exists( destination ) );
            Assert.Equal( "first", File.ReadAllText( Path.Combine( source, "a.txt" ) ) );
            Assert.Equal( "second", File.ReadAllText( Path.Combine( source, "b.txt" ) ) );
        }
        finally
        {
            File.SetUnixFileMode( source, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }
    }

    private static void AssertCleanupFailure( IOException error, string folder, int publicationError )
    {
        var failure = Assert.IsType<PublicationCleanupException>( error );
        Assert.Equal( folder, failure.Folder );
        var causes = Assert.IsType<AggregateException>( failure.InnerException ).InnerExceptions;
        Assert.Equal( 2, causes.Count );
        Assert.Equal( publicationError, Assert.IsType<IOException>( causes[0] ).HResult );
        Assert.Same( failure.CleanupFailure, causes[1] );
    }

    private string Stage( )
    {
        var source = Path.Combine( _root, "staging" );
        Directory.CreateDirectory( source );
        File.WriteAllText( Path.Combine( source, "a.txt" ), "first" );
        File.WriteAllText( Path.Combine( source, "b.txt" ), "second" );

        return source;
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
