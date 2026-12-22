using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>
/// An MP4 replay with an ffmpeg that lacks x264, as distributions ship that leave patented formats out. The stand-in fails with ffmpeg's own
/// words and otherwise writes what it was fed, so a file shows which frames its encoder got.
/// </summary>
[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
[Trait( "Category", "Linux" )]
public sealed class ReplayEncoderTests : IDisposable
{
    private const int Width = 64;

    private const int Height = 48;

    private const int BytesPerPixel = 4;

    private const string UnknownEncoder = "[vost#0:0 @ 0x55] Unknown encoder '$codec'\nError opening output files: Encoder not found";

    private const string UnopenedEncoder = "[enc:$codec @ 0x55] Error while opening encoder - maybe incorrect parameters such as bit_rate\nNothing was written";

    private static readonly ReplayFileOptions Options = new( 0, 2, ReplaySize.Automatic, ReplayLivePage.White );

    private readonly string _folder = Directory.CreateTempSubdirectory( "wayscriber-replay-encoder" ).FullName;

    private CaptureConfig Capture => new( ) { ScreenshotDirectory = _folder };

    public void Dispose( ) => Directory.Delete( _folder, recursive: true );

    /// <summary>The first refusal takes a part of the frames before it fails, so the next encoder must get them all again.</summary>
    [Theory]
    [InlineData( UnknownEncoder, "libx264", "libx264 libopenh264" )]
    [InlineData( UnopenedEncoder, "libx264", "libx264 libopenh264" )]
    [InlineData( UnknownEncoder, "libx264 libopenh264", "libx264 libopenh264 mpeg4" )]
    [InlineData( UnknownEncoder, "none", "libx264" )]
    public async Task TheNextEncoderGetsEveryFrameWhenFfmpegCannotUseOne( string error, string refused, string tried )
    {
        using var ffmpeg = Ffmpeg( refused, error );
        var request = Request( ReplayFormat.Mp4 );

        var saved = await new ReplayExportService( new ProcessRunner( ), encoder: ffmpeg.Path )
            .SaveAsync( request, Capture, _ => null, null, null, TestContext.Current.CancellationToken );

        var plan = ReplayPlan.For( request.View.Size, request.StepMilliseconds, ReplayFormat.Mp4, Options );
        Assert.Equal( tried.Split( ' ' ), File.ReadAllLines( ffmpeg.Path + ".tried" ) );
        Assert.Equal( ".mp4", Path.GetExtension( saved.Path ) );
        Assert.Equal( ( long ) plan.Frames * Width * Height * BytesPerPixel, new FileInfo( saved.Path! ).Length );
        Assert.Single( Directory.GetFiles( _folder ) );
    }

    [Fact]
    public async Task WithoutAnyEncoderTheNoticeNamesTheMissingOneAndOffersAGif( )
    {
        using var ffmpeg = Ffmpeg( "libx264 libopenh264 mpeg4", UnknownEncoder );

        var saved = await new ReplayExportService( new ProcessRunner( ), encoder: ffmpeg.Path )
            .SaveAsync( Request( ReplayFormat.Mp4 ), Capture, _ => null, null, null, TestContext.Current.CancellationToken );

        Assert.Null( saved.Path );
        Assert.Equal( new FixedWorkerNotice( WorkerNoticeId.VideoEncoderMissing ), saved.Notice );
        Assert.Contains( "GIF", saved.Notice.Format( UiText.English ) );
        Assert.Empty( Directory.GetFiles( _folder ) );
    }

    /// <summary>Another failure, such as a full disk, would only repeat itself with another encoder.</summary>
    [Fact]
    public async Task AnyOtherFailureIsReportedAtOnce( )
    {
        using var ffmpeg = Ffmpeg( "libx264", "av_interleaved_write_frame(): No space left on device" );

        var saved = await new ReplayExportService( new ProcessRunner( ), encoder: ffmpeg.Path )
            .SaveAsync( Request( ReplayFormat.Mp4 ), Capture, _ => null, null, null, TestContext.Current.CancellationToken );

        Assert.Equal( ["libx264"], File.ReadAllLines( ffmpeg.Path + ".tried" ) );
        Assert.Equal( new ReplayEncodeFailedNotice( "av_interleaved_write_frame(): No space left on device" ), saved.Notice );
    }

    [Fact]
    public void TheFirstEncoderIsAskedAsEver( )
    {
        var plan = ReplayPlan.For( new( Width, Height ), [200], ReplayFormat.Mp4, Options );

        var command = plan.Commands( ReplayFormat.Mp4, "out" )[0];

        string[] expected =
        [
            "-hide_banner", "-loglevel", "error", "-y", "-f", "rawvideo", "-pix_fmt", "bgra", "-s", "64x48", "-r", "5", "-i", "pipe:0",
            "-c:v", "libx264", "-preset", "veryfast", "-crf", "23", "-pix_fmt", "yuv420p", "-movflags", "+faststart", "-f", "mp4", "out"
        ];

        Assert.Equal( expected, command );
    }

    /// <summary>Each encoder's options are ones the installed ffmpeg takes, for every encoder it has.</summary>
    [Theory]
    [InlineData( 0, "libx264" )]
    [InlineData( 1, "libopenh264" )]
    [InlineData( 2, "mpeg4" )]
    public async Task ARealFfmpegTakesTheOptionsOfEveryEncoderItHas( int index, string name )
    {
        var stop = TestContext.Current.CancellationToken;
        var limits = new ProcessLimits( TimeSpan.FromSeconds( 30 ) );
        var listed = await new ProcessRunner( ).RunAsync( "ffmpeg", ["-hide_banner", "-encoders"], limits, cancellationToken: stop );
        Assert.SkipUnless( listed.Success && listed.Text.Contains( $" {name} ", StringComparison.Ordinal ), $"This ffmpeg has no {name}." );
        var request = Request( ReplayFormat.Mp4 );
        var plan = ReplayPlan.For( request.View.Size, request.StepMilliseconds, ReplayFormat.Mp4, Options );
        var output = Path.Combine( _folder, "video" );

        var encoded = await new ProcessRunner( ).RunAsync( "ffmpeg", plan.Commands( ReplayFormat.Mp4, output )[index], limits, cancellationToken: stop,
            feed: ( input, token ) => Task.Run( ( ) => ReplayExportService.WriteFrames( input, request, plan, _ => null, null, null, token ), token ) );

        Assert.True( encoded.Success, encoded.Error );
        string[] count = ["-v", "error", "-count_frames", "-show_entries", "stream=nb_read_frames", "-of", "csv=p=0", output];
        var probe = await new ProcessRunner( ).RunAsync( "ffprobe", count, limits, cancellationToken: stop );
        Assert.Equal( plan.Frames, int.Parse( probe.Text.Trim( ).TrimEnd( ',' ), CultureInfo.InvariantCulture ) );
    }

    /// <summary>
    /// Notes the encoder it is asked for. A refused one reads the first bytes and fails with the error; another copies its input to the output.
    /// </summary>
    private static StandInTool Ffmpeg( string refused, string error ) => new( $$"""
        while [ "$1" != -c:v ]; do shift; done
        codec=$2
        for last; do :; done
        echo "$codec" >> "$0.tried"
        case " {{refused}} " in
          *" $codec "*)
            head -c 1000 > /dev/null
            printf "{{error.Replace( "\n", "\\n", StringComparison.Ordinal )}}\n" >&2
            exit 8 ;;
        esac
        cat > "$last"
        """.ReplaceLineEndings( "\n" ) + "\n" );

    private static SaveReplay Request( ReplayFormat format )
    {
        var session = Session.Create( );
        var page = Scene.Create( "Page" );
        ImmutableArray<Scene> frames = [page, page with { Name = "Later" }, page];
        var view = new Viewport( new( Width, Height ) );

        return new( new( 1 ), session, page.Id, frames, view, format, [200, 200], Options, "Whiteboard - Page 1", "Whiteboard", "Page 1" );
    }
}
