using SharpMarker.Config.Storage;
using SharpMarker.Services.Capture;

namespace SharpMarker.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class CaptureFileSaverTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-next-capture-file-" ).FullName;

    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData( "{board}-%Y", "Plan %Y-2026", null )]
    [InlineData( "{board}%", "Plan %Y%", "%" )]
    [InlineData( "{board}-%q", "Plan %Y-%q", "%q" )]
    public void DateTokensOnlyExpandInTheTemplate( string template, string expected, string? unknown )
    {
        var now = new DateTimeOffset( 2026, 12, 12, 0, 0, 0, TimeSpan.Zero );

        var name = CaptureFilename.Format( template, new( "Page", "Plan %Y" ), now );

        Assert.Equal( expected, name );
        Assert.Equal( unknown, CaptureFilename.UnknownPlaceholder( template ) );
    }

    [Fact]
    [Trait( "Category", "Unix" )]
    public void NamingIsPrivateAndCollisionSafeWithoutTruncatingEarlierCaptures( )
    {
        var saver = new CaptureFileSaver( );
        var time = new DateTimeOffset( 2026, 10, 5, 1, 2, 3,
            TimeSpan.Zero );

        var first = saver.Save( _root, "{scene}_%Y-%m-%d_%H%M%S", new( "Board/one" ), "png", [1, 2], time,
            Stop );

        var second = saver.Save( _root, "{scene}_%Y-%m-%d_%H%M%S", new( "Board/one" ), "png", [3, 4], time,
            Stop );

        var firstFile = Assert.IsType<CaptureFileResult.Published>( first );
        var secondFile = Assert.IsType<CaptureFileResult.Published>( second );
        Assert.Equal( "Board_one_2026-10-05_010203.png", Path.GetFileName( firstFile.Path ) );
        Assert.Equal( "Board_one_2026-10-05_010203_1.png", Path.GetFileName( secondFile.Path ) );
        Assert.Equal( new byte[] { 1, 2 }, File.ReadAllBytes( firstFile.Path ) );
        Assert.Equal( UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode( firstFile.Path ) );
        Assert.DoesNotContain( Directory.GetFiles( _root ), path => path.Contains( ".tmp-", StringComparison.Ordinal ) );
    }

    /// <summary>
    /// The screenshot directory expands as every configured path does, so <c>$NAME</c> and <c>${NAME}</c> never become literal folders under
    /// the daemon's working directory.
    /// </summary>
    [Theory]
    [InlineData( "$WAYSCRIBER_CAPTURE_FILE_TEST_ROOT/shots" )]
    [InlineData( "${WAYSCRIBER_CAPTURE_FILE_TEST_ROOT}/shots" )]
    public void TheScreenshotDirectoryExpandsEnvironmentVariables( string configured )
    {
        Environment.SetEnvironmentVariable( "WAYSCRIBER_CAPTURE_FILE_TEST_ROOT", _root );
        var directory = CaptureFileSaver.PrepareDirectory( configured );

        Assert.Equal( Path.Combine( _root, "shots" ), directory );
        Assert.True( Directory.Exists( directory ) );
    }

    /// <summary>{scene}, {board} and {page} are filled in one pass, so a name holding a token keeps it as it is.</summary>
    [Fact]
    public void ANameTemplateNamesTheBoardAndThePage( )
    {
        var time = new DateTimeOffset( 2026, 10, 5, 1, 2, 3,
            TimeSpan.Zero );

        var saved = new CaptureFileSaver( ).Save( _root, "{board}_{page}_{scene}_%Y", new( "Draft {page}", "White/board", "Page 2" ), "pdf", [37, 80], time,
            Stop );

        var file = Assert.IsType<CaptureFileResult.Published>( saved );
        Assert.Equal( "White_board_Page 2_Draft {page}_2026.pdf", Path.GetFileName( file.Path ) );
    }

    /// <summary>A long name in another script is cut between whole characters to fit a file name's 255 bytes, with room for the extension.</summary>
    [Fact]
    public void ALongNameInAnotherScriptFitsAFileName( )
    {
        var board = new string( 'Ж', 64 );
        var page = new string( 'Я', 64 );

        var saved = new CaptureFileSaver( ).Save( _root, "{scene}", new( board + " - " + page, board, page ), "pdf", [37, 80], DateTimeOffset.UtcNow,
            Stop );

        var file = Assert.IsType<CaptureFileResult.Published>( saved );
        var name = Path.GetFileName( file.Path );
        Assert.True( System.Text.Encoding.UTF8.GetByteCount( name ) <= 255 );
        Assert.StartsWith( board, name, StringComparison.Ordinal );
        Assert.EndsWith( ".pdf", name, StringComparison.Ordinal );
    }

    [Fact]
    public void FailedWriteLeavesNoPartialCaptureOrTemporaryFile( )
    {
        var files = FileOperations.Durable with
        {
            WriteNewFile = ( path, _ ) =>
            {
                File.WriteAllBytes( path, [1] );

                throw new IOException( "Disk full" );
            }
        };

        var result = new CaptureFileSaver( files ).Save( _root, "image", new( "Board" ), "png", [1, 2], DateTimeOffset.UtcNow,
            Stop );

        var failed = Assert.IsType<CaptureFileResult.NotPublished>( result );
        Assert.NotNull( failed.Failure.Format( UiText.English ) );
        Assert.Empty( Directory.GetFiles( _root ) );
    }

    [Fact]
    public void ADirectoryFlushFailureReportsThePublishedPathRatherThanWritingAnotherCopy( )
    {
        var files = FileOperations.Durable with { FlushDirectory = _ => throw new IOException( "Flush failed" ) };
        var result = new CaptureFileSaver( files ).Save( _root, "image", new( "Board" ), "png", [1, 2], DateTimeOffset.UtcNow,
            Stop );

        var warning = Assert.IsType<CaptureFileResult.PublishedUnconfirmed>( result );
        Assert.NotNull( warning.Warning.Format( UiText.English ) );
        Assert.Single( Directory.GetFiles( _root ) );
        Assert.Equal( new byte[] { 1, 2 }, File.ReadAllBytes( warning.Path ) );
    }

    [Fact]
    public void APdfIsSavedAsAPdfAndItsErrorsSayPdf( )
    {
        var time = new DateTimeOffset( 2026, 10, 17, 10, 15, 0,
            TimeSpan.Zero );

        var saved = new CaptureFileSaver( ).Save( _root, "{scene}_%Y-%m-%d_%H%M%S", new( "Scene 1" ), "pdf", [37, 80, 68, 70], time,
            Stop );

        var file = Assert.IsType<CaptureFileResult.Published>( saved );
        Assert.Equal( "Scene 1_2026-10-17_101500.pdf", Path.GetFileName( file.Path ) );
        var empty = new CaptureFileSaver( ).Save( _root, "x", new( "Scene 1" ), "pdf", [], time, Stop );
        var failed = Assert.IsType<CaptureFileResult.NotPublished>( empty );
        Assert.Equal( "The PDF is empty", failed.Failure.Format( UiText.English ) );
    }

    /// <summary>An export canceled while its file is written, or after but before it is published, leaves no file behind.</summary>
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ACanceledSaveLeavesNoFile( bool during )
    {
        using var stop = new CancellationTokenSource( );
        var files = FileOperations.Durable with
        {
            WriteNewFile = ( path, write ) =>
            {
                if ( during )
                {
                    stop.Cancel( );
                }

                FileOperations.Durable.WriteNewFile( path, write );
                stop.Cancel( );
            }
        };

        Assert.ThrowsAny<OperationCanceledException>( ( ) => new CaptureFileSaver( files ).Save( _root, "deck", new( "Scene" ), "pdf", new byte[3 << 20],
            DateTimeOffset.UtcNow, stop.Token ) );

        Assert.Empty( Directory.GetFiles( _root ) );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
