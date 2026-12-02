using SharpMarker.Config.Storage;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Capture;

namespace SharpMarker.Services.Tests;

/// <summary>
/// A save collects the temporaries that a killed process left in the screenshot folder once they are a day old: a screenshot's or a PDF's
/// file, an unfinished Markdown staging folder, and a replay's extensionless file. A younger one may still be written and stays, and so
/// do published exports, malformed names and entries whose types do not match the temporary they could be.
/// </summary>
[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class CaptureTemporariesTests : IDisposable
{
    private static readonly DateTimeOffset Now = new( 2026, 11, 9, 12, 0, 0, TimeSpan.Zero );

    private readonly string _root = Directory.CreateTempSubdirectory( "sm-capture-temporaries-" ).FullName;

    [Fact]
    public void ASaveCollectsTheTemporariesOlderThanADay( )
    {
        var capture = WrittenAt( WriteFile( ".capture.tmp-0123456789abcdef0123456789abcdef" ), TimeSpan.FromDays( 2 ) );
        var staging = WrittenAt( WriteFolder( ".markdown.tmp-456789abcdef0123456789abcdef0123", "page-01.png" ), TimeSpan.FromDays( 2 ) );
        var replay = WrittenAt( WriteFile( ".replay.tmp-89abcdef0123456789abcdef01234567" ), TimeSpan.FromDays( 2 ) );
        var recent = WrittenAt( WriteFile( ".capture.tmp-cdef0123456789abcdef0123456789ab" ), TimeSpan.FromHours( 1 ) );
        var other = WrittenAt( WriteFile( "notes.txt" ), TimeSpan.FromDays( 2 ) );

        var saved = new CaptureFileSaver( ).Save( _root, "shot", new( "Board" ), "png", [1, 2], Now, TestContext.Current.CancellationToken );

        Assert.IsType<CaptureFileResult.Published>( saved );
        Assert.False( File.Exists( capture ) );
        Assert.False( Directory.Exists( staging ) );
        Assert.False( File.Exists( replay ) );
        Assert.True( File.Exists( recent ) );
        Assert.True( File.Exists( other ) );
    }

    [Theory]
    [InlineData( ".capture.tmp-my-kept-export", "png" )]
    [InlineData( ".capture.tmp-0123456789abcdef0123456789abcdef", "pdf" )]
    [InlineData( ".markdown.tmp-my-kept-export", "png" )]
    [InlineData( ".markdown.tmp-0123456789abcdef0123456789abcdef", "png" )]
    [InlineData( ".replay.tmp-my-kept-export", "mp4" )]
    [InlineData( ".replay.tmp-0123456789abcdef0123456789abcdef", "mp4" )]
    [InlineData( ".replay.tmp-0123456789abcdef0123456789abcdef", "gif" )]
    public void ASaveKeepsPublishedFilesWhoseTemplatesUseTemporaryPrefixes( string template, string suffix )
    {
        var saver = new CaptureFileSaver( );
        var work = WriteFile( "finished-work" );
        var warning = new FixedWorkerNotice( WorkerNoticeId.ReplaySavedUnconfirmed );
        var first = saver.Publish( _root, template, new( "Board" ), suffix, work, Now, warning, TestContext.Current.CancellationToken );
        var file = Assert.IsType<CaptureFileResult.Published>( first );

        var published = file.Path;
        WrittenAt( published, TimeSpan.FromDays( 2 ) );

        var next = saver.Save( _root, "shot", new( "Board" ), "png", [1, 2], Now, TestContext.Current.CancellationToken );

        Assert.IsType<CaptureFileResult.Published>( next );
        Assert.True( File.Exists( published ) );
        Assert.Equal( new byte[] { 1 }, File.ReadAllBytes( published ) );
    }

    [Theory]
    [InlineData( ".capture.tmp-0123", false )]
    [InlineData( ".capture.tmp-0123456789abcdef0123456789abcdeg", false )]
    [InlineData( ".capture.tmp-0123456789abcdef0123456789abcdef-extra", false )]
    [InlineData( ".capture.tmp-0123456789abcdef0123456789abcdef ", false )]
    [InlineData( ".capture.tmp-0123456789abcdef0123456789abcdef", true )]
    [InlineData( ".replay.tmp-0123456789abcdef0123456789abcdef", true )]
    [InlineData( ".markdown.tmp-0123456789abcdef0123456789abcdef", false )]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void ASaveKeepsNamesAndEntryKindsThatNoTemporaryUses( string name, bool directory )
    {
        var entry = directory ? WriteFolder( name, "keep.txt" ) : WriteFile( name );
        WrittenAt( entry, TimeSpan.FromDays( 2 ) );

        var saved = new CaptureFileSaver( ).Save( _root, "shot", new( "Board" ), "png", [1, 2], Now, TestContext.Current.CancellationToken );

        Assert.IsType<CaptureFileResult.Published>( saved );
        Assert.True( Path.Exists( entry ) );
        if ( directory )
        {
            Assert.Equal( new byte[] { 1 }, File.ReadAllBytes( Path.Combine( entry, "keep.txt" ) ) );
        }
    }

    [Fact]
    public void ATemporaryThatVanishesWhileCollectingLeavesTheRestCollected( )
    {
        string[] stale =
        [
            WrittenAt( WriteFile( ".capture.tmp-0123456789abcdef0123456789abcdef" ), TimeSpan.FromDays( 2 ) ),
            WrittenAt( WriteFile( ".capture.tmp-456789abcdef0123456789abcdef0123" ), TimeSpan.FromDays( 2 ) ),
            WrittenAt( WriteFile( ".replay.tmp-89abcdef0123456789abcdef01234567" ), TimeSpan.FromDays( 2 ) )
        ];
        string? vanished = null;
        var files = FileOperations.UserFiles with
        {
            IsRegularFile = path =>
            {
                // Another save collects the first temporary between the listing and this check.
                if ( vanished is null && stale.Contains( path ) )
                {
                    vanished = path;
                    File.Delete( path );
                }

                return FileOperations.UserFiles.IsRegularFile( path );
            }
        };

        CaptureTemporaries.Collect( _root, Now, files );

        Assert.NotNull( vanished );
        Assert.Empty( Directory.GetFileSystemEntries( _root ) );
    }

    private string WriteFile( string name )
    {
        var path = Path.Combine( _root, name );
        File.WriteAllBytes( path, [1] );

        return path;
    }

    private string WriteFolder( string name, params string[] files )
    {
        var folder = Directory.CreateDirectory( Path.Combine( _root, name ) ).FullName;
        foreach ( var file in files )
        {
            File.WriteAllBytes( Path.Combine( folder, file ), [1] );
        }

        return folder;
    }

    /// <summary>Dates <paramref name="path"/> as last written <paramref name="before"/> the save.</summary>
    private static string WrittenAt( string path, TimeSpan before )
    {
        var written = (Now - before).UtcDateTime;
        if ( Directory.Exists( path ) )
        {
            Directory.SetLastWriteTimeUtc( path, written );

            return path;
        }

        File.SetLastWriteTimeUtc( path, written );

        return path;
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
