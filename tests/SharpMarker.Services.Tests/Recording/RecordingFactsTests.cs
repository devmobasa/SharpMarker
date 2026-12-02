using SharpMarker.Config;
using SharpMarker.Services.Processes;
using SharpMarker.Services.Recording;

namespace SharpMarker.Services.Tests;

public sealed class RecordingFactsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-take-facts" ).FullName;

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task TheTimestampFileOwnsTheFactsAndTheRecoveredFileDate( )
    {
        var started = new DateTimeOffset( 2026, 11, 1, 10, 7, 0, TimeSpan.Zero );
        var take = Directory.CreateDirectory( Path.Combine( _root, "take" ) ).FullName;
        var video = Path.Combine( take, "take.mkv" );
        File.WriteAllBytes( video, new byte[124] );
        File.WriteAllText( video + ".ts", "monotonic_microsec\trealtime_microsec\n42\t" + started.ToUnixTimeMilliseconds( ) * 1000 + "\n" );
        File.SetLastWriteTimeUtc( video, started.AddMinutes( 8 ).UtcDateTime );

        var facts = Assert.Single( RecordingTake.ReadUnfinished( _root ) );

        Assert.Equal( started, facts.Started );
        Assert.Equal( TimeSpan.FromMinutes( 8 ), facts.Duration );
        Assert.Equal( 124, facts.Bytes );
        Assert.Equal( take, facts.Folder );

        var recorder = new ScreenRecording( _root, new ProcessRunner( ), muxer: "/nonexistent/ffmpeg" );
        var capture = new CaptureConfig { ScreenshotDirectory = Path.Combine( _root, "saved" ), PdfFilenameTemplate = "%Y-%m-%d_%H%M%S" };
        var saved = await recorder.RecoverAsync( capture, CancellationToken.None );
        var expected = started.ToLocalTime( ).ToString( "yyyy-MM-dd_HHmmss", System.Globalization.CultureInfo.InvariantCulture ) + ".mkv";

        Assert.Equal( expected, Path.GetFileName( saved.Path ) );
    }

    [Theory]
    [InlineData( "" )]
    [InlineData( "monotonic_microsec\trealtime_microsec\n42\tbad\n" )]
    [InlineData( "monotonic_microsec\trealtime_microsec\n42\t9223372036854775807\n" )]
    public void MissingOrInvalidTimestampsKeepTheVideoAvailable( string timestamp )
    {
        var take = Directory.CreateDirectory( Path.Combine( _root, "take" ) ).FullName;
        var video = Path.Combine( take, "take.mkv" );
        File.WriteAllText( video, "video" );
        File.WriteAllText( video + ".ts", timestamp );

        var facts = Assert.Single( RecordingTake.ReadUnfinished( _root ) );

        Assert.Null( facts.Started );
        Assert.Equal( 5, facts.Bytes );
        Assert.Equal( TimeSpan.Zero, facts.Duration );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
