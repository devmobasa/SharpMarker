using System.Runtime.Versioning;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Capture;

namespace SharpMarker.Services.Tests;

public sealed partial class MarkdownExportServiceTests
{
    [Fact]
    public void AMissingPageKeepsThePreparationFailureAndPublishesNothing( )
    {
        using var fixture = new ExportFixture( 1 );
        var snapshot = fixture.Request.Snapshot;
        var request = fixture.Request with { Snapshot = snapshot with { Document = snapshot.Document with { Scenes = [] } } };
        var result = new MarkdownExportService( ).Save( request, fixture.Capture, new( ), 1, _ => null, DateTimeOffset.UnixEpoch,
            TestContext.Current.CancellationToken );

        var failed = Assert.IsType<CaptureFileResult.NotPublished>( result );
        Assert.Equal( new FixedWorkerNotice( WorkerNoticeId.ExportSceneGone ), failed.Failure );
        Assert.Empty( Directory.GetFileSystemEntries( fixture.Root ) );
    }

    [Theory]
    [InlineData( 0 )]
    [InlineData( 1 )]
    [InlineData( 3 )]
    public void CancelBeforeWorkBetweenPagesAndBeforePublicationLeavesNothing( int cancelAfter )
    {
        using var fixture = new ExportFixture( 3 );
        using var stop = new CancellationTokenSource( );
        var progress = new List<(int, int)>( );
        if ( cancelAfter == 0 )
        {
            stop.Cancel( );
        }

        Assert.Throws<OperationCanceledException>( ( ) => fixture.Save( stop: stop.Token, progress: ( done, total ) =>
        {
            progress.Add( (done, total) );
            if ( done == cancelAfter )
            {
                stop.Cancel( );
            }
        } ) );

        Assert.Equal( cancelAfter, progress.Count );
        Assert.All( progress, value => Assert.Equal( 3, value.Item2 ) );
        Assert.Empty( Directory.GetFileSystemEntries( fixture.Root ) );
    }

    [Theory]
    [InlineData( 1 )]
    [InlineData( 3 )]
    public void DiskFullDuringPictureOrMarkdownWriteRemovesAllStagingFilesAndReportsTheError( int failAt )
    {
        using var fixture = new ExportFixture( 2 );
        var writes = 0;
        var files = FileOperations.Durable with
        {
            WriteNewFile = ( path, write ) => FileOperations.Durable.WriteNewFile( path, stream =>
            {
                writes++;
                if ( writes == failAt )
                {
                    stream.WriteByte( 1 );

                    throw new IOException( "No space left on device" );
                }

                write( stream );
            } )
        };

        var result = fixture.Save( new( files ), TestContext.Current.CancellationToken );
        var failed = Assert.IsType<CaptureFileResult.NotPublished>( result );
        Assert.Equal( "The board could not be saved as Markdown: No space left on device", failed.Failure.Format( UiText.English ) );
        Assert.Equal( "无法将画板保存为 Markdown：No space left on device", failed.Failure.Format( UiText.SimplifiedChinese ) );
        Assert.Empty( Directory.GetFileSystemEntries( fixture.Root ) );
    }

    [Fact]
    public void CancelAfterTheFinalWriteStillRemovesEverythingBeforePublication( )
    {
        using var fixture = new ExportFixture( 1 );
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var files = FileOperations.Durable with
        {
            WriteNewFile = ( path, write ) =>
            {
                FileOperations.Durable.WriteNewFile( path, write );
                if ( Path.GetFileName( path ) == "board.md" )
                {
                    stop.Cancel( );
                }
            }
        };

        Assert.Throws<OperationCanceledException>( ( ) => fixture.Save( new( files ), stop.Token ) );
        Assert.Empty( Directory.GetFileSystemEntries( fixture.Root ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void ExhaustedSuffixesReportTheTranslatedReasonAndRemoveStaging( )
    {
        using var fixture = new ExportFixture( 1 );
        Directory.CreateDirectory( Path.Combine( fixture.Root, fixture.Request.Name ) );
        for ( var suffix = 1; suffix <= 999; suffix++ )
        {
            Directory.CreateDirectory( Path.Combine( fixture.Root, fixture.Request.Name + "_" + suffix ) );
        }

        var result = fixture.Save( stop: TestContext.Current.CancellationToken );
        var failed = Assert.IsType<CaptureFileResult.NotPublished>( result );
        Assert.Equal( "All numbered Markdown folder names are taken", failed.Failure.Format( UiText.English ) );
        Assert.Equal( "所有带编号的 Markdown 文件夹名称均已被占用", failed.Failure.Format( UiText.SimplifiedChinese ) );
        Assert.Equal( 1000, Directory.GetDirectories( fixture.Root ).Length );
        Assert.DoesNotContain( Directory.GetDirectories( fixture.Root ),
            path => Path.GetFileName( path ).StartsWith( ".markdown.tmp-", StringComparison.Ordinal ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void FailedCleanupNamesTheRecognizablyUnfinishedFolder( bool cancel )
    {
        using var fixture = new ExportFixture( 1 );
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var files = FileOperations.Durable with
        {
            WriteNewFile = ( _, _ ) =>
            {
                if ( cancel )
                {
                    stop.Cancel( );
                    stop.Token.ThrowIfCancellationRequested( );
                }

                throw new IOException( "No space left on device" );
            },
            DeleteDirectory = _ => throw new UnauthorizedAccessException( "Permission denied" )
        };

        var result = fixture.Save( new( files ), stop.Token );
        var failed = Assert.IsType<CaptureFileResult.NotPublished>( result );
        var folder = Assert.Single( Directory.GetDirectories( fixture.Root ) );
        Assert.StartsWith( ".markdown.tmp-", Path.GetFileName( folder ) );
        Assert.Equal( "Unfinished Markdown files could not be removed: " + folder + ": Permission denied", failed.Failure.Format( UiText.English ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void PublicationRollbackFailureKeepsItsCleanupNoticeWhenCancellationPrecedesTheFault( bool cancel )
    {
        using var fixture = new ExportFixture( 1 );
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var folder = Path.Combine( fixture.Root, "unfinished-publication" );
        Directory.CreateDirectory( folder );
        File.WriteAllText( Path.Combine( folder, "foreign.txt" ), "keep" );
        var publication = new IOException( "Publication failed" );
        var cleanup = new UnauthorizedAccessException( "Permission denied" );
        var failure = new PublicationCleanupException( folder, publication, cleanup );
        var files = FileOperations.Durable with
        {
            FlushDirectory = path =>
            {
                FileOperations.Durable.FlushDirectory( path );
                if ( path != fixture.Root )
                {
                    if ( cancel )
                    {
                        stop.Cancel( );
                    }

                    throw failure;
                }
            }
        };

        var result = fixture.Save( new( files ), stop.Token );
        var failed = Assert.IsType<CaptureFileResult.NotPublished>( result );
        var notice = Assert.IsType<MarkdownExportNotice>( failed.Failure );
        Assert.Equal( MarkdownExportTextKey.CleanupFailed, notice.Key );
        Assert.Equal( folder + ": Permission denied", notice.Detail );
        Assert.Equal( "Unfinished Markdown files could not be removed: " + folder + ": Permission denied", notice.Format( UiText.English ) );
        Assert.Equal( "无法删除未完成的 Markdown 文件：" + folder + ": Permission denied", notice.Format( UiText.SimplifiedChinese ) );
        Assert.Equal( cancel, stop.IsCancellationRequested );
        Assert.Equal( [folder], Directory.GetDirectories( fixture.Root ) );
        Assert.Equal( "keep", File.ReadAllText( Path.Combine( folder, "foreign.txt" ) ) );
    }

    [Fact]
    [Trait( "Category", "Unix" )]
    [UnsupportedOSPlatform( "windows" )]
    public void UnwritableOutputReportsFailureWithoutPublishing( )
    {
        Assert.SkipWhen( OperatingSystem.IsWindows( ), "The folder is made unwritable through Unix file modes." );

        using var fixture = new ExportFixture( 1 );
        var blocked = Path.Combine( fixture.Root, "blocked" );
        Directory.CreateDirectory( blocked );
        File.SetUnixFileMode( blocked, UnixFileMode.UserRead | UnixFileMode.UserExecute );
        try
        {
            var result = new MarkdownExportService( ).Save( fixture.Request, fixture.Capture with { ScreenshotDirectory = blocked }, new( ), 1,
                _ => null, DateTimeOffset.UnixEpoch, TestContext.Current.CancellationToken );
            var failed = Assert.IsType<CaptureFileResult.NotPublished>( result );
            Assert.StartsWith( "The board could not be saved as Markdown: ", failed.Failure.Format( UiText.English ) );
            Assert.StartsWith( "无法将画板保存为 Markdown：", failed.Failure.Format( UiText.SimplifiedChinese ) );
            Assert.Empty( Directory.GetFileSystemEntries( blocked ) );
        }
        finally
        {
            File.SetUnixFileMode( blocked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void ProgressCountsAllPagesAndFlushFailureDistinguishesAnAlreadyPublishedFolder( )
    {
        using var fixture = new ExportFixture( 3 );
        var files = FileOperations.Durable with
        {
            FlushDirectory = path =>
            {
                if ( path == fixture.Root )
                {
                    throw new IOException( "Flush failed" );
                }

                FileOperations.Durable.FlushDirectory( path );
            }
        };

        var progress = new List<(int, int)>( );
        var result = fixture.Save( new( files ), TestContext.Current.CancellationToken, progress: ( done, total ) => progress.Add( (done, total) ) );
        Assert.Equal( [(1, 3), (2, 3), (3, 3)], progress );
        var warning = Assert.IsType<CaptureFileResult.PublishedUnconfirmed>( result );
        Assert.Equal( "The Markdown folder was saved, but its durability could not be confirmed: Flush failed", warning.Warning.Format( UiText.English ) );
        var folder = Assert.Single( Directory.GetDirectories( fixture.Root ) );
        Assert.Equal( 4, Directory.GetFiles( folder ).Length );
        Assert.True( File.Exists( Path.Combine( folder, "board.md" ) ) );
    }

    /// <summary>
    /// A folder published before its flush failed is saved: the result names its document beside the warning, as a screenshot's does.
    /// It once named nothing, as if the export had failed.
    /// </summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public void AFolderPublishedBeforeItsFlushFailedIsReturnedWithTheWarning( )
    {
        using var fixture = new ExportFixture( 1 );
        var files = FileOperations.Durable with { FlushDirectory = path => FlushUnless( path, fixture.Root ) };

        var result = fixture.Save( new( files ), TestContext.Current.CancellationToken );

        var folder = Assert.Single( Directory.GetDirectories( fixture.Root ) );
        var warning = Assert.IsType<CaptureFileResult.PublishedUnconfirmed>( result );
        Assert.Equal( Path.Combine( folder, "board.md" ), warning.Path );
        Assert.Equal( "The Markdown folder was saved, but its durability could not be confirmed: Flush failed", warning.Warning.Format( UiText.English ) );
    }

    /// <summary>Flushes <paramref name="path"/>, or fails when it is <paramref name="failing"/>, as a full disk can.</summary>
    private static void FlushUnless( string path, string failing )
    {
        if ( path == failing )
        {
            throw new IOException( "Flush failed" );
        }

        FileOperations.Durable.FlushDirectory( path );
    }
}
