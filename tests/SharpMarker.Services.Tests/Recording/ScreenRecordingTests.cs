using System.Net.Sockets;
using System.Text;
using SharpMarker.Config;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Processes;
using SharpMarker.Services.Recording;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>
/// A take from start to file, against a stand-in recorder: a small shell script for the process, and <see cref="AnswerStop"/> for the socket it listens on,
/// which answers the recorder's real protocol. The real program is proved by <c>smproof demo screen-recording</c>, as a stand-in only knows what it was told.
/// </summary>
public sealed partial class ScreenRecordingTests : IAsyncLifetime
{
    /// <summary>Started, it writes its first frame mark and a video and waits until its socket has been told to stop.</summary>
    private const string StandIn = """
        #!/bin/sh
        output=""
        ipc=""
        while [ $# -gt 0 ]; do
          case "$1" in
            -o) output="$2"; shift 2 ;;
            -ipc) ipc="$2"; shift 2 ;;
            *) shift ;;
          esac
        done
        printf video > "$output"
        touch "$output.ts"
        while [ ! -f "$ipc.stop" ]; do sleep 0.02; done
        rm -f "$ipc"
        """;

    private const string Refuses = """
        #!/bin/sh
        echo "gsr error: no capture source" >&2
        exit 3
        """;

    private const string NoMuxer = "/nonexistent/ffmpeg";

    private readonly string _folder = Directory.CreateTempSubdirectory( "wayscriber-recording" ).FullName;

    private string Root => Path.Combine( _folder, "takes" );

    private string Saved => Path.Combine( _folder, "saved" );

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ScreenRecordingExplicitlyDisablesTheCursor( bool rememberScreen )
    {
        var recording = Recorder( NoMuxer );
        var take = RecordingTake.For( Root );

        var arguments = recording.Arguments( take, rememberScreen ).ToList( );

        var index = arguments.IndexOf( "-cursor" );
        Assert.True( index >= 0 );
        Assert.Equal( "no", arguments[index + 1] );
    }

    private string Script( string body )
    {
        if ( !OperatingSystem.IsLinux( ) )
        {
            throw new PlatformNotSupportedException( "Recorder stand-ins require Linux." );
        }

        // A child starting on another test thread must never inherit a writer to an executable script.
        var tracked = body.Replace( "#!/bin/sh", "printf '%s\\n' \"$$\" >> \"" + ChildIds + "\"", StringComparison.Ordinal );
        var tool = new StandInTool( tracked.ReplaceLineEndings( "\n" ), "recorder" );
        _tools.Add( tool );

        return tool.Path;
    }

    private ScreenRecording Recorder( string recorder, string muxer = NoMuxer, string? root = null )
    {
        var recording = new ScreenRecording( root ?? Root, new ProcessRunner( ), recorder, muxer );
        _recordings.Add( recording );

        return recording;
    }

    /// <summary>Listens on the take's socket as the real recorder does: one request, answered once the file is saved. Returns what it was asked.</summary>
    private Task<string> AnswerStop( )
    {
        var socket = Path.Combine( Directory.GetDirectories( Root ).Single( ), "gsr.sock" );
        var listener = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        listener.Bind( new UnixDomainSocketEndPoint( socket ) );
        listener.Listen( );

        var answer = AnswerAsync( listener, socket, _lifetime.Token );
        _answers.Add( answer );

        return answer;
    }

    private static async Task<string> AnswerAsync( Socket listener, string socket, CancellationToken stop )
    {
        using ( listener )
        {
            using var client = await listener.AcceptAsync( stop );
            using var stream = new NetworkStream( client, ownsSocket: false );
            var asked = await ReadRequestAsync( stream, stop );
            File.WriteAllText( socket + ".stop", "" );
            await client.SendAsync( "{\"id\":1,\"result\":\"ok\",\"data\":\"saved\"}\n"u8.ToArray( ), SocketFlags.None, stop );

            return asked;
        }
    }

    private static async Task<string> ReadRequestAsync( Stream stream, CancellationToken stop )
    {
        using var request = new MemoryStream( );
        var buffer = new byte[1];
        while ( await stream.ReadAsync( buffer, stop ) != 0 )
        {
            request.WriteByte( buffer[0] );
            if ( buffer[0] == '\n' )
            {
                break;
            }
        }

        return Encoding.UTF8.GetString( request.ToArray( ) );
    }

    private CaptureConfig Capture => new( ) { ScreenshotDirectory = Saved };

    [Fact]
    public async Task AMissingRecorderSaysSoAndLeavesNothing( )
    {
        var failure = await StartAsync( Recorder( "/nonexistent/gpu-screen-recorder" ), false, ( ) => { }, TestContext.Current.CancellationToken );

        Assert.Equal( "Install gpu-screen-recorder to record the screen", failure!.Format( UiText.English ) );
        Assert.Empty( Directory.GetDirectories( Root ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ARefusalGivesTheRecordersReason( )
    {
        var failure = await StartAsync( Recorder( Script( Refuses ) ), false, ( ) => { }, TestContext.Current.CancellationToken );

        Assert.Contains( "no capture source", failure!.Format( UiText.English ), StringComparison.Ordinal );
        Assert.Empty( Directory.GetDirectories( Root ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task RecordingWaitsForTheSharingExplanationBeforeStartingTheRecorder( )
    {
        var stop = TestContext.Current.CancellationToken;
        var recording = Recorder( Script( Refuses ) );
        var explained = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var lifecycle = new AcquisitionLifecycle( _ => Task.CompletedTask, token => explained.Task.WaitAsync( token ) );

        var starting = recording.StartAsync( false, ( ) => { }, stop, lifecycle );

        Assert.False( starting.IsCompleted );
        Assert.False( Directory.Exists( Root ) );

        explained.SetResult( );
        var failure = await starting;

        Assert.Contains( "no capture source", failure!.Format( UiText.English ), StringComparison.Ordinal );
    }

    /// <summary>Closing the screen chooser is a choice, not a failure, and leaves nothing behind.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ClosingTheChooserCancelsQuietly( )
    {
        var failure = await StartAsync( Recorder( Script( "#!/bin/sh\nexit 60\n" ) ), false, ( ) => { }, TestContext.Current.CancellationToken );

        Assert.Equal( "Recording cancelled", failure!.Format( UiText.English ) );
        Assert.Empty( Directory.GetDirectories( Root ) );
    }

    /// <summary>Without a working muxer the take is still saved, as Matroska: a recording must not be lost to a missing helper.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task StoppingSavesTheTakeAndClearsItsFolder( )
    {
        var stop = TestContext.Current.CancellationToken;
        var recording = Recorder( Script( StandIn ) );

        Assert.Null( await StartAsync( recording, false, ( ) => { }, stop ) );

        var asked = AnswerStop( );
        var saved = await recording.StopAsync( Capture, stop );

        Assert.Equal( "{\"id\":1,\"name\":\"stop\"}\n", await asked );
        Assert.Equal( ".mkv", Path.GetExtension( saved.Path ) );
        Assert.True( File.Exists( saved.Path ) );
        Assert.Empty( Directory.GetDirectories( Root ) );
    }

    /// <summary>
    /// A second start while a take runs is refused and leaves that take running, so a stop still ends and saves it. A second start once
    /// replaced the running take's recorder, which then outlived the app, as it is started to survive its parent.
    /// </summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ASecondStartIsRefusedAndTheRunningTakeKept( )
    {
        var stop = TestContext.Current.CancellationToken;
        var recording = Recorder( Script( StandIn ) );
        Assert.Null( await StartAsync( recording, false, ( ) => { }, stop ) );

        await Assert.ThrowsAsync<InvalidOperationException>( ( ) => recording.StartAsync( false, ( ) => { }, stop ) );

        Assert.Single( Directory.GetDirectories( Root ) );
        var asked = AnswerStop( );
        var saved = await recording.StopAsync( Capture, stop );
        Assert.Equal( "{\"id\":1,\"name\":\"stop\"}\n", await asked );
        Assert.True( File.Exists( saved.Path ) );
        Assert.Empty( Directory.GetDirectories( Root ) );
    }

    /// <summary>
    /// A take that starts while a leftover scan runs, between the scan's look at the phase and its listing of folders, is not a leftover: the
    /// discard leaves it, and it records and saves. The scan once read the phase first, so it listed the new folder as left behind.
    /// </summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ATakeStartingDuringALeftoverScanIsNotALeftover( )
    {
        var stop = TestContext.Current.CancellationToken;
        ScreenRecording? recording = null;
        Task<WorkerNotice?>? starting = null;
        recording = new ScreenRecording( Root, new ProcessRunner( ), Script( StandIn ), NoMuxer, find: root =>
        {
            starting ??= StartAsync( recording!, false, ( ) => { }, stop );

            return RecordingTake.Find( root );
        } );

        _recordings.Add( recording );

        await recording.DiscardAsync( stop );

        Assert.Null( await starting! );
        Assert.Single( Directory.GetDirectories( Root ) );
        var asked = AnswerStop( );
        var saved = await recording.StopAsync( Capture, stop );
        Assert.Equal( "{\"id\":1,\"name\":\"stop\"}\n", await asked );
        Assert.True( File.Exists( saved.Path ) );
    }

    /// <summary>A recording asks which screen unless the setting says to remember, and with it off nothing is kept that turning it on would take.</summary>
    [Theory]
    [InlineData( false, "no" )]
    [InlineData( true, "yes" )]
    [Trait( "Category", "Linux" )]
    public async Task AScreenIsOnlyRememberedWhenAskedTo( bool remember, string restore )
    {
        var stop = TestContext.Current.CancellationToken;
        var token = Path.Combine( Root, "portal-token" );
        var seen = Path.Combine( _folder, "arguments" );
        Directory.CreateDirectory( Root );
        File.WriteAllText( token, "an old choice" );
        var script = StandIn.Replace( "output=\"\"", "printf '%s\\n' \"$@\" > \"" + seen + "\"\noutput=\"\"", StringComparison.Ordinal );
        var recording = Recorder( Script( script ) );

        Assert.Null( await StartAsync( recording, remember, ( ) => { }, stop ) );

        var arguments = File.ReadAllLines( seen );
        var asked = AnswerStop( );
        await recording.StopAsync( Capture, stop );
        await asked;

        Assert.Equal( restore, arguments[Array.IndexOf( arguments, "-restore-portal-session" ) + 1] );
        Assert.Equal( remember, File.Exists( token ) );
        Assert.Equal( remember, arguments[Array.IndexOf( arguments, "-portal-session-token-filepath" ) + 1] == token );
    }

    /// <summary>A recorder nothing can reach is ended at once, not after a wait, and what it wrote is still saved.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ARecorderThatCannotBeToldToStopIsEndedAndItsTakeKept( )
    {
        var stop = TestContext.Current.CancellationToken;
        var recording = Recorder( Script( StandIn ) );

        Assert.Null( await StartAsync( recording, false, ( ) => { }, stop ) );

        var saved = await recording.StopAsync( Capture, stop ).WaitAsync( TimeSpan.FromSeconds( 5 ), stop );

        Assert.True( File.Exists( saved.Path ) );
    }

    /// <summary>What an earlier run left lies beside the take under way, which neither Discard nor the search for leftovers may touch.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task TheTakeUnderWayIsNotALeftover( )
    {
        var stop = TestContext.Current.CancellationToken;
        var recording = Recorder( Script( StandIn ) );

        Assert.Null( await StartAsync( recording, false, ( ) => { }, stop ) );

        await recording.DiscardAsync( stop );

        Assert.Empty( await recording.FindUnfinishedAsync( stop ) );

        var asked = AnswerStop( );
        var saved = await recording.StopAsync( Capture, stop );
        await asked;

        Assert.True( File.Exists( saved.Path ) );
    }

    /// <summary>A take has its folder while it waits for the chooser, long before it has a recorder, and cleaning up must not take it for a leftover.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ATakeStillStartingIsNotALeftover( )
    {
        var stop = TestContext.Current.CancellationToken;
        var script = StandIn.Replace( "touch \"$output.ts\"", "sleep 1\ntouch \"$output.ts\"", StringComparison.Ordinal );
        var recording = Recorder( Script( script ) );
        var starting = StartAsync( recording, false, ( ) => { }, stop );
        while ( !Directory.Exists( Root ) || Directory.GetDirectories( Root ).Length == 0 )
        {
            await Task.Delay( 10, stop );
        }

        await recording.DiscardAsync( stop );

        Assert.Null( await starting );

        var asked = AnswerStop( );
        var saved = await recording.StopAsync( Capture, stop );
        await asked;

        Assert.True( File.Exists( saved.Path ) );
    }

    /// <summary>A recorder that is there but says nothing may still be writing, so its take is neither offered nor deleted.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ARecorderThatSaysNothingIsLeftAlone( )
    {
        var stop = TestContext.Current.CancellationToken;
        var recorder = Script( StandIn );

        var recording = Recorder( recorder );

        Assert.Null( await StartAsync( recording, false, ( ) => { }, stop ) );

        var socket = Path.Combine( Directory.GetDirectories( Root ).Single( ), "gsr.sock" );
        using var listener = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        listener.Bind( new UnixDomainSocketEndPoint( socket ) );
        listener.Listen( );
        var next = new ScreenRecording( Root, new ProcessRunner( ), recorder, NoMuxer, TimeSpan.FromMilliseconds( 150 ) );
        _recordings.Add( next );

        Assert.Empty( await next.FindUnfinishedAsync( stop ) );

        await next.DiscardAsync( stop );

        Assert.Single( Directory.GetDirectories( Root ) );

        await recording.AbandonAsync( );
    }

    /// <summary>A closing app ends its recorder, as it would otherwise go on recording, and the take is there on the next start.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ClosingEndsTheRecorderAndKeepsTheTake( )
    {
        var stop = TestContext.Current.CancellationToken;
        var recorder = Script( StandIn );
        var recording = Recorder( recorder );

        Assert.Null( await StartAsync( recording, false, ( ) => { }, stop ) );

        var asked = AnswerStop( );
        await recording.EndForShutdownAsync( );
        await recording.EndForShutdownAsync( );

        Assert.Equal( "{\"id\":1,\"name\":\"stop\"}\n", await asked );
        Assert.Single( await Recorder( recorder ).FindUnfinishedAsync( stop ) );
    }

    /// <summary>A start that was given up on leaves no recorder running and nothing on disk, and giving up twice does no harm.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AbandoningATakeEndsItAndDeletesIt( )
    {
        var recording = Recorder( Script( StandIn ) );

        Assert.Null( await StartAsync( recording, false, ( ) => { }, TestContext.Current.CancellationToken ) );

        await recording.AbandonAsync( );
        await recording.AbandonAsync( );

        Assert.Empty( Directory.GetDirectories( Root ) );
    }

    /// <summary>A recorder that outlived a crash is told to finish, and its take can be recovered.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ATakeLeftByACrashIsFoundAndRecovered( )
    {
        var stop = TestContext.Current.CancellationToken;
        var recorder = Script( StandIn );

        Assert.Null( await StartAsync( Recorder( recorder ), false, ( ) => { }, stop ) );

        _ = AnswerStop( );
        var next = Recorder( recorder );

        Assert.Single( await next.FindUnfinishedAsync( stop ) );

        var saved = await next.RecoverAsync( Capture, stop );

        Assert.True( File.Exists( saved.Path ) );
        Assert.Empty( await next.FindUnfinishedAsync( stop ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task DiscardDeletesWhatACrashLeft( )
    {
        var stop = TestContext.Current.CancellationToken;
        var recorder = Script( StandIn );
        Assert.Null( await StartAsync( Recorder( recorder ), false, ( ) => { }, stop ) );
        _ = AnswerStop( );
        var next = Recorder( recorder );
        await next.FindUnfinishedAsync( stop );

        await next.DiscardAsync( stop );

        Assert.Empty( Directory.GetDirectories( Root ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ARecorderThatEndsByItselfSaysSo( )
    {
        var stop = TestContext.Current.CancellationToken;
        var ended = new TaskCompletionSource( );
        var recorder = Script( StandIn );
        var recording = Recorder( recorder );

        Assert.Null( await StartAsync( recording, false, ended.SetResult, stop ) );
        _ = AnswerStop( );
        await Recorder( recorder ).FindUnfinishedAsync( stop );

        await ended.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), stop );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task NothingRecordedIsNotSaved( )
    {
        var saved = await Recorder( Script( StandIn ) ).StopAsync( Capture, TestContext.Current.CancellationToken );

        Assert.Null( saved.Path );
        Assert.Equal( "The recording has nothing in it", saved.Notice.Format( UiText.English ) );
    }

    /// <summary>The MP4 is the real streams copied across, checked with the real tools where they are installed.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ARealMuxerMakesAnMp4WithoutEncodingAgain( )
    {
        var stop = TestContext.Current.CancellationToken;
        var runner = new ProcessRunner( );
        var version = await runner.RunAsync( "ffmpeg", ["-version"], new( TimeSpan.FromSeconds( 10 ) ), cancellationToken: stop );
        if ( !version.Success )
        {
            Assert.Skip( "ffmpeg is not installed." );
        }

        var sample = Path.Combine( _folder, "sample.mkv" );
        string[] make =
        [
            "-hide_banner", "-loglevel", "error", "-y", "-f", "lavfi", "-i", "testsrc=d=0.3:s=64x36:r=10", "-c:v", "libx264", "-pix_fmt", "yuv420p", sample
        ];

        await runner.RunAsync( "ffmpeg", make, new( TimeSpan.FromSeconds( 30 ) ), cancellationToken: stop );

        var script = StandIn.Replace( "printf video > \"$output\"", "cp \"" + sample + "\" \"$output\"", StringComparison.Ordinal );
        var recording = Recorder( Script( script ), "ffmpeg" );
        Assert.Null( await StartAsync( recording, false, ( ) => { }, stop ) );
        _ = AnswerStop( );

        var saved = await recording.StopAsync( Capture, stop );

        Assert.Equal( ".mp4", Path.GetExtension( saved.Path ) );
        Assert.True( new FileInfo( saved.Path! ).Length > 0 );
    }
}
