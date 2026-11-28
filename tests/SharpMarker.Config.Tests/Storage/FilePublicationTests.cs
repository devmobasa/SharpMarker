using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

/// <summary>The one publisher every durable whole-file write goes through.</summary>
public sealed class FilePublicationTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory( "sm-publication-" );

    [Fact]
    public void PublishedBytesAreWrittenWithoutACopy( )
    {
        var path = Path.Combine( _directory.FullName, "large.bin" );
        var bytes = new byte[4 * 1024 * 1024];
        Random.Shared.NextBytes( bytes );
        FileOperations.Durable.Publish( path, bytes );

        var before = GC.GetAllocatedBytesForCurrentThread( );
        FileOperations.Durable.Publish( path, bytes );
        var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;

        Assert.Equal( bytes, File.ReadAllBytes( path ) );
        Assert.True( allocated < 65_536, $"{allocated} bytes to publish {bytes.Length}" );
        Assert.Empty( Directory.GetFiles( _directory.FullName, "*.tmp-*" ) );
    }

    [Fact]
    public void APublicationThatMayNotReplaceLeavesTheEarlierFileAndNoTemporary( )
    {
        var path = Path.Combine( _directory.FullName, "kept.bin" );
        File.WriteAllBytes( path, [1, 2, 3] );

        void Publish( ) => FileOperations.Durable.Publish( path, stream => stream.Write( [4, 5, 6] ), replace: false, flushDirectory: false );

        Assert.ThrowsAny<IOException>( Publish );

        Assert.Equal( [1, 2, 3], File.ReadAllBytes( path ) );
        Assert.Empty( Directory.GetFiles( _directory.FullName, "*.tmp-*" ) );
    }

    /// <summary>
    /// A file another program creates at the export's name after every check, just before the move, stays as it was: the publication fails
    /// as a collision and leaves no staged temporary.
    /// </summary>
    [Fact]
    public void AFileCreatedJustBeforeTheMoveStaysAndThePublicationFails( )
    {
        var path = Path.Combine( _directory.FullName, "export.png" );
        var files = FileOperations.Exports with
        {
            Move = ( source, destination, replace ) =>
                FileOperations.MoveFile( source, destination, replace, ( ) => File.WriteAllText( destination, Theirs ) )
        };

        Assert.ThrowsAny<IOException>( ( ) => files.Publish( path, "ours"u8.ToArray( ), replace: false ) );

        Assert.Equal( Theirs, File.ReadAllText( path ) );
        Assert.Empty( Directory.GetFiles( _directory.FullName, "*.tmp-*" ) );
    }

    public void Dispose( ) => _directory.Delete( true );

    /// <summary>Another program's file.</summary>
    private const string Theirs = "theirs";
}
