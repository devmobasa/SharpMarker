using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

/// <summary>
/// The move that publishes a new export never replaces a file at its name: the exclusive rename, and on a filesystem without one the hard
/// link that follows, both fail on a taken name, and a filesystem with neither refuses the move.
/// </summary>
public sealed class FileMoveNoReplaceTests : IDisposable
{
    private const int Exists = 17; // EEXIST

    private const int UnsupportedFlags = 22; // EINVAL

    private const int NotImplemented = 38; // ENOSYS

    private const int DarwinNotImplemented = 78; // ENOSYS on macOS

    private const int NoHardLinks = 1; // EPERM

    private const int IoFailure = 5; // EIO

    private readonly string _root = Directory.CreateTempSubdirectory( "sm-file-move-" ).FullName;

    [Fact]
    public void TheExclusiveRenameMovesToAFreeName( )
    {
        SkipOnWindows( );
        var (staged, destination) = Stage( );

        NativeFiles.MoveFileNoReplace( staged, destination );

        Assert.False( File.Exists( staged ) );
        Assert.Equal( Ours, File.ReadAllText( destination ) );
    }

    [Fact]
    public void AFileCreatedJustBeforeTheExclusiveRenameStays( )
    {
        SkipOnWindows( );
        var (staged, destination) = Stage( );

        var error = Assert.ThrowsAny<IOException>( ( ) =>
            NativeFiles.MoveFileNoReplace( staged, destination, ( ) => File.WriteAllText( destination, Theirs ) ) );

        Assert.Equal( Exists, error.HResult );
        Assert.Equal( Theirs, File.ReadAllText( destination ) );
        Assert.Equal( Ours, File.ReadAllText( staged ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void WithoutTheExclusiveRenameAHardLinkPublishesTheFileAndTheStagedNameGoes( bool missingCall )
    {
        SkipOnWindows( );
        var (staged, destination) = Stage( );
        var unsupported = !missingCall ? UnsupportedFlags : OperatingSystem.IsMacOS( ) ? DarwinNotImplemented : NotImplemented;

        NativeFiles.MoveFileNoReplace( staged, destination, ( _, _ ) => unsupported, NativeFiles.LinkExclusively, NativeFiles.RemoveName );

        Assert.False( File.Exists( staged ) );
        Assert.Equal( Ours, File.ReadAllText( destination ) );
    }

    [Fact]
    public void WithoutTheExclusiveRenameAFileCreatedJustBeforeTheLinkStays( )
    {
        SkipOnWindows( );
        var (staged, destination) = Stage( );

        int Link( string source, string target )
        {
            File.WriteAllText( target, Theirs );

            return NativeFiles.LinkExclusively( source, target );
        }

        var error = Assert.ThrowsAny<IOException>( ( ) =>
            NativeFiles.MoveFileNoReplace( staged, destination, ( _, _ ) => UnsupportedFlags, Link, NativeFiles.RemoveName ) );

        Assert.Equal( Exists, error.HResult );
        Assert.Equal( Theirs, File.ReadAllText( destination ) );
        Assert.Equal( Ours, File.ReadAllText( staged ) );
    }

    /// <summary>A filesystem with neither an exclusive rename nor hard links is refused with a reason; nothing is renamed over the name.</summary>
    [Fact]
    public void AFilesystemWithNeitherIsRefusedWithoutRenaming( )
    {
        SkipOnWindows( );
        var (staged, destination) = Stage( );

        var error = Assert.ThrowsAny<IOException>( ( ) =>
            NativeFiles.MoveFileNoReplace( staged, destination, ( _, _ ) => UnsupportedFlags, ( _, _ ) => NoHardLinks, NativeFiles.RemoveName ) );

        Assert.Contains( "neither a rename nor a hard link that cannot replace another file", error.Message, StringComparison.Ordinal );
        Assert.False( File.Exists( destination ) );
        Assert.Equal( Ours, File.ReadAllText( staged ) );
    }

    /// <summary>Any other rename failure is reported as it is, with no fallback.</summary>
    [Fact]
    public void AnotherRenameFailureIsReportedWithoutLinking( )
    {
        SkipOnWindows( );
        var (staged, destination) = Stage( );
        var links = 0;

        var error = Assert.ThrowsAny<IOException>( ( ) => NativeFiles.MoveFileNoReplace( staged, destination, ( _, _ ) => IoFailure, ( _, _ ) =>
        {
            links++;

            return 0;
        }, NativeFiles.RemoveName ) );

        Assert.Equal( IoFailure, error.HResult );
        Assert.Equal( 0, links );
        Assert.False( File.Exists( destination ) );
    }

    /// <summary>Once the link has published the file, a staged name that cannot be removed leaves it published and is never rolled back.</summary>
    [Fact]
    public void AStagedNameThatCannotBeRemovedLeavesTheLinkedFilePublished( )
    {
        SkipOnWindows( );
        var (staged, destination) = Stage( );

        NativeFiles.MoveFileNoReplace( staged, destination, ( _, _ ) => UnsupportedFlags, NativeFiles.LinkExclusively, _ => IoFailure );

        Assert.Equal( Ours, File.ReadAllText( destination ) );
        Assert.Equal( Ours, File.ReadAllText( staged ) );
    }

    public void Dispose( ) => Directory.Delete( _root, true );

    private (string Staged, string Destination) Stage( )
    {
        var staged = Path.Combine( _root, "export.png.tmp-staged" );
        File.WriteAllText( staged, Ours );

        return (staged, Path.Combine( _root, "export.png" ));
    }

    private static void SkipOnWindows( ) =>
        Assert.SkipWhen( OperatingSystem.IsWindows( ), "Windows publishes with MoveFileEx without MOVEFILE_REPLACE_EXISTING." );

    private const string Ours = "ours";

    private const string Theirs = "theirs";
}
