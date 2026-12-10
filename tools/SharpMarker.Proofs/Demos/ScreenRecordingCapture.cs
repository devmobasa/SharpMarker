using System.Globalization;
using System.Text.Json.Nodes;
using SharpMarker.Domain;
using SharpMarker.Tooling;
using SkiaSharp;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// A real screen recording from the palette to a saved MP4, through GPU Screen Recorder and the ScreenCast portal of the owned compositor, on its own bus and
/// PipeWire. The share picker is a script that answers with the TEST output, as a person would. The video must show a stroke drawn during the take, which
/// proves the overlay itself is captured. Stopping must end the take at once, and each take must ask which screen, as remembering it is a setting that is off.
/// </summary>
internal static class ScreenRecordingCapture
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.ScreenRecording, "Record the real screen through the portal into an MP4.",
        [ProofOptions.AppOption], [], [], Run );

    private const int Width = 1280;

    private const int Height = 800;

    /// <summary>How far apart a pixel's channels must be, summed, to count as changed, as video compression moves every pixel a little.</summary>
    private const int ChangedChannels = 90;

    /// <summary>The least a stroke this long covers in the video.</summary>
    private const int LeastStrokePixels = 2000;

    /// <summary>The most it covers: more would be something else changing than the stroke.</summary>
    private const int MostStrokePixels = 12000;

    private const int EncodedStrokeMarginPixels = 16;

    /// <summary>How far into a take a frame is taken from before the stroke is drawn, and from its end one after it.</summary>
    private const double BeforeStrokeSeconds = 1.2;

    private const double AfterStrokeSeconds = 1.0;

    /// <summary>The longest the take may run: it holds twice and draws once, so more means a stop was not obeyed.</summary>
    private const double MostTakeSeconds = 12;

    private const int HoldMilliseconds = 2000;

    private const double PortalStartSeconds = 2.5;

    private const double RecordingStartSeconds = 30;

    private const double SaveSeconds = 40;

    /// <summary>Where the stroke is drawn, apart from the toolbar and the recording chip.</summary>
    private static readonly SKRectI Stroke = new( 300, 300, 900, 520 );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, Width, Height, cancellation: cancellation )
            .ConfigureAwait( false );

        await StartPortal( overlay, cancellation )
            .ConfigureAwait( false );

        var folder = Directory.CreateDirectory( overlay.Private( LocalNames.Home, LocalNames.Saved ) )
            .FullName;

        var config = overlay.Config( LocalNames.ConfigJson, Configuration( folder ) );
        var environment = await LoggingRecorder( overlay, cancellation )
            .ConfigureAwait( false );

        using var desktop = Png.Load( await overlay
            .Screenshot( LocalNames.DesktopPng )
            .ConfigureAwait( false ) );

        var app = await overlay
            .Launch( "app", [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], environment, gpu: true, cancellation: cancellation )
            .ConfigureAwait( false );

        try
        {
            await Take( overlay, app, folder, 1, cancellation )
                .ConfigureAwait( false );

            await Take( overlay, app, folder, 2, cancellation )
                .ConfigureAwait( false );
        }
        finally
        {
            KeepRecorderLog( overlay );
        }

        var video = Path.Combine( overlay.Output, LocalNames.VideoMp4 );
        File.Copy( SavedVideos( folder )[0], video, overwrite: true );

        var facts = await Examine( overlay, video, desktop, cancellation )
            .ConfigureAwait( false );

        var choices = File.ReadAllLines( overlay.Private( LocalNames.TemporaryFolder, LocalNames.PickerLog ) ).Length;
        Proof.Require( choices == 2, $"The screen was asked for {choices} times; each of the two takes must ask" );
        facts[LocalNames.ScreenChoices] = choices;

        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        overlay.Keep( LocalNames.RecordingJson, facts );

        return facts;
    }

    /// <summary>One recording, until its file is in the folder.</summary>
    private static async Task Take( OwnedOverlay overlay, OverlayApp app, string folder, int count, CancellationToken cancellation )
    {
        await Record( overlay, app, cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => SavedVideos( folder ).Length >= count, app.Process, "The saved recording", SaveSeconds, cancellation )
            .ConfigureAwait( false );
    }

    private static JsonObject Configuration( string folder ) => new( )
    {
        [ToolingTokens.PropertyNames.SchemaVersion] = 1,
        [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
        [PropertyNames.Capture] = new JsonObject { [LocalNames.ScreenshotDirectory] = folder },
        [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
    };

    /// <summary>The services a desktop already runs: PipeWire with its session manager, and the portal with a picker that needs nobody.</summary>
    private static async Task StartPortal( OwnedOverlay overlay, CancellationToken cancellation )
    {
        var portal = Directory.CreateDirectory( overlay.Private( ConfigTokens.EnvironmentNames.XDGCONFIGHOME, ProtocolNames.XdgDesktopPortal ) )
            .FullName;

        await File
            .WriteAllTextAsync( Path.Combine( portal, PathNames.PortalsConf ), LocalNames.PortalsConfiguration, cancellation )
            .ConfigureAwait( false );

        var picker = overlay.Private( LocalNames.Home, LocalNames.Picker );
        await File
            .WriteAllTextAsync( picker, LocalNames.PickerScript( overlay.Private( LocalNames.TemporaryFolder, LocalNames.PickerLog ) ), cancellation )
            .ConfigureAwait( false );

        if ( OperatingSystem.IsLinux( ) )
        {
            File.SetUnixFileMode( picker, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }

        var hypr = Directory.CreateDirectory( overlay.Private( ConfigTokens.EnvironmentNames.XDGCONFIGHOME, LocalNames.Hypr ) )
            .FullName;

        await File
            .WriteAllTextAsync( Path.Combine( hypr, LocalNames.XdphConf ), LocalNames.PortalBackendConfiguration( picker ), cancellation )
            .ConfigureAwait( false );

        var wirePlumber = Directory.CreateDirectory( overlay.Private( ConfigTokens.EnvironmentNames.XDGCONFIGHOME, LocalNames.WirePlumberFolder ) )
            .FullName;

        await File
            .WriteAllTextAsync( Path.Combine( wirePlumber, LocalNames.VideoOnlyConf ), LocalNames.VideoOnly, cancellation )
            .ConfigureAwait( false );

        overlay.Spawn( [LocalNames.PipeWire], LocalNames.PipeWire );
        overlay.Spawn( [LocalNames.WirePlumber], LocalNames.WirePlumber );
        overlay.Spawn( [WidgetCommands.UsrLibXdgDesktopPortalHyprland], ProtocolNames.PortalBackend );
        overlay.Spawn( [WidgetCommands.UsrLibXdgDesktopPortal, WidgetCommands.Verbose], ProtocolNames.PortalFrontend );
        await Task
            .Delay( TimeSpan.FromSeconds( PortalStartSeconds ), cancellation )
            .ConfigureAwait( false );
    }

    /// <summary>Puts a recorder first on the application's PATH that runs the real one and keeps what it says about a failed take.</summary>
    private static async Task<Dictionary<string, string>> LoggingRecorder( OwnedOverlay overlay, CancellationToken cancellation )
    {
        var folder = Directory.CreateDirectory( overlay.Private( LocalNames.Home, LocalNames.Tools ) )
            .FullName;

        var recorder = Path.Combine( folder, LocalNames.Recorder );
        var log = overlay.Private( LocalNames.TemporaryFolder, LocalNames.RecorderLog );
        await File
            .WriteAllTextAsync( recorder, LocalNames.RecorderScript( overlay.Which( LocalNames.Recorder ), log ), cancellation )
            .ConfigureAwait( false );

        if ( OperatingSystem.IsLinux( ) )
        {
            File.SetUnixFileMode( recorder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }

        return new( StringComparer.Ordinal ) { [ToolingTokens.PropertyNames.PATH] = folder + ":" + overlay.Environment[ToolingTokens.PropertyNames.PATH] };
    }

    private static void KeepRecorderLog( OwnedOverlay overlay )
    {
        var log = overlay.Private( LocalNames.TemporaryFolder, LocalNames.RecorderLog );
        if ( File.Exists( log ) )
        {
            File.Copy( log, Path.Combine( overlay.Output, LocalNames.RecorderLog ), overwrite: true );
        }
    }

    /// <summary>Starts from the palette and the start dialog, draws while recording, and stops from the canvas.</summary>
    private static async Task Record( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await overlay
            .Palette( LocalNames.RecordScreen )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Nodes( LocalNames.StartButton )
                .Any( ), "The start dialog", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        var profile = overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, ConfigTokens.PathNames.Wayscriber );
        var recordings = Path.Combine( profile, ConfigTokens.PathNames.Recordings );
        await OwnedOverlay
            .Wait( ( ) => FirstFrameArrived( recordings ), app.Process, "The recorder's first frame", RecordingStartSeconds, cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.State[LocalNames.OverlayMapped]?.GetValue<bool>( ) == true,
                "The drawing overlay returns after the chooser", RecordingStartSeconds, cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( HoldMilliseconds, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( $"warp {Stroke.Left} {Stroke.Top}\ndown\nmove {Stroke.MidX} {Stroke.Bottom}\nmove {Stroke.Right} {Stroke.Top}\nup", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 90 90", cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( HoldMilliseconds, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );
    }

    private static bool FirstFrameArrived( string root ) => Directory.Exists( root ) &&
        Directory.EnumerateFiles( root, LocalNames.FirstFramePattern, SearchOption.AllDirectories ).Any( );

    private static string[] SavedVideos( string folder )
    {
        var videos = Directory.GetFiles( folder, LocalNames.AnyMp4 );
        Array.Sort( videos, StringComparer.Ordinal );

        return videos;
    }

    /// <summary>What the video holds, and the two frames that show the overlay was captured.</summary>
    private static async Task<JsonObject> Examine( OwnedOverlay overlay, string video, SKBitmap desktop, CancellationToken cancellation )
    {
        var first = Path.Combine( overlay.Output, LocalNames.FirstPng );
        var before = Path.Combine( overlay.Output, LocalNames.BeforePng );
        var after = Path.Combine( overlay.Output, LocalNames.AfterPng );
        var last = Path.Combine( overlay.Output, LocalNames.LastPng );
        await Frame( overlay, ["-i", video], first, cancellation )
            .ConfigureAwait( false );

        await Frame( overlay, ["-ss", Seconds( BeforeStrokeSeconds ), "-i", video], before, cancellation )
            .ConfigureAwait( false );

        await Frame( overlay, ["-sseof", Seconds( -AfterStrokeSeconds ), "-i", video], after, cancellation )
            .ConfigureAwait( false );

        await Frame( overlay, ["-sseof", Seconds( -AfterStrokeSeconds ), "-i", video, "-vf", "reverse"], last, cancellation )
            .ConfigureAwait( false );

        var strokePixels = ExamineFrames( first, before, after, last, desktop );

        var duration = await Probe( overlay, video, [LocalNames.Duration], cancellation )
            .ConfigureAwait( false );

        var seconds = double.Parse( duration, CultureInfo.InvariantCulture );
        Proof.Require( seconds < MostTakeSeconds, $"The take ran {seconds} seconds: stopping did not stop it" );

        return new JsonObject
        {
            [ToolingTokens.PropertyNames.Passed] = true,
            [LocalNames.Facts] = await Probe( overlay, video, [LocalNames.Stream], cancellation )
                .ConfigureAwait( false ),
            [LocalNames.TakeSeconds] = seconds,
            [LocalNames.StrokePixels] = strokePixels
        };
    }

    private static int ExamineFrames( string first, string before, string after, string last, SKBitmap desktop )
    {
        using var initial = Png.Load( first );
        using var unmarked = Png.Load( before );
        using var marked = Png.Load( after );
        using var final = Png.Load( last );
        using var paper = new SKBitmap( Width, Height );
        var color = BoardColors.Whiteboard;
        paper.Erase( new( color.R, color.G, color.B ) );
        var expectedInk = Stroke;
        expectedInk.Inflate( EncodedStrokeMarginPixels, EncodedStrokeMarginPixels );

        Proof.Require( OutsideInkIsClean( initial, desktop, default ) || OutsideInkIsClean( initial, paper, default ), "Chrome in the first frame" );
        Proof.Require( OutsideInkIsClean( unmarked, paper, default ), "Chrome before the stroke" );
        Proof.Require( OutsideInkIsClean( marked, paper, expectedInk ), "Chrome outside the stroke" );
        Proof.Require( OutsideInkIsClean( final, paper, expectedInk ), "Chrome in the last frame" );
        var strokePixels = ChangedPixels( unmarked, marked, Stroke );
        var finalInk = ChangedPixels( unmarked, final, Stroke );
        Proof.Require( strokePixels is >= LeastStrokePixels and <= MostStrokePixels, $"The stroke is not in the video: {strokePixels} pixels" );
        Proof.Require( finalInk is >= LeastStrokePixels and <= MostStrokePixels, $"The stroke is not in the last frame: {finalInk} pixels" );

        return strokePixels;
    }

    internal static bool OutsideInkIsClean( SKBitmap delivered, SKBitmap reference, SKRectI ink )
    {
        if ( delivered.Width != reference.Width || delivered.Height != reference.Height )
        {
            return false;
        }

        for ( var y = 0; y < delivered.Height; y++ )
        {
            for ( var x = 0; x < delivered.Width; x++ )
            {
                if ( !ink.Contains( x, y ) && IsChanged( delivered.GetPixel( x, y ), reference.GetPixel( x, y ) ) )
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static async Task Frame( OwnedOverlay overlay, IEnumerable<string> input, string image, CancellationToken cancellation )
    {
        string[] arguments = ["-hide_banner", "-loglevel", "error", "-y", .. input, "-frames:v", "1", image];
        var result = await ToolProcess
            .Run( overlay.Which( LocalNames.Ffmpeg ), arguments, environment: overlay.Environment, cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( result.ExitCode == 0 && File.Exists( image ), "ffmpeg could not read a frame of the video: " + result.Error );
    }

    private static string Seconds( double seconds ) => seconds.ToString( CultureInfo.InvariantCulture );

    private static async Task<string> Probe( OwnedOverlay overlay, string video, string[] entries, CancellationToken cancellation )
    {
        string[] arguments = ["-hide_banner", "-loglevel", "error", "-select_streams", "v:0", "-show_entries", .. entries, "-of", "csv=p=0", video];
        var result = await ToolProcess
            .Run( overlay.Which( LocalNames.Ffprobe ), arguments, environment: overlay.Environment, cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( result.ExitCode == 0, "ffprobe could not read the video: " + result.Error );

        return result.Output.Trim( );
    }

    private static int ChangedPixels( SKBitmap before, SKBitmap after, SKRectI area )
    {
        var changed = 0;
        for ( var y = area.Top; y < area.Bottom; y++ )
        {
            for ( var x = area.Left; x < area.Right; x++ )
            {
                changed += IsChanged( before.GetPixel( x, y ), after.GetPixel( x, y ) ) ? 1 : 0;
            }
        }

        return changed;
    }

    private static bool IsChanged( SKColor first, SKColor second )
    {
        var distance = Math.Abs( first.Red - second.Red ) + Math.Abs( first.Green - second.Green ) + Math.Abs( first.Blue - second.Blue );

        return distance >= ChangedChannels;
    }
}

file static class LocalNames
{
    internal const string AfterPng = "after-stroke.png";

    internal const string AnyMp4 = "*.mp4";

    internal const string BeforePng = "before-stroke.png";

    internal const string ConfigJson = "recording.json";

    internal const string DesktopPng = "desktop-before-recording.png";

    internal const string Duration = "format=duration";

    internal const string Facts = "video";

    internal const string Ffmpeg = "ffmpeg";

    internal const string Ffprobe = "ffprobe";

    internal const string FirstPng = "first-frame.png";

    internal const string FirstFramePattern = "*.ts";

    internal const string Home = "HOME";

    internal const string Hypr = "hypr";

    internal const string LastPng = "last-frame.png";

    internal const string OverlayMapped = "OverlayMapped";

    internal const string Picker = "pick-the-test-output";

    internal const string PickerLog = "picker.log";

    internal const string PipeWire = "pipewire";

    internal const string PortalsConfiguration = "[preferred]\ndefault=hyprland\n";

    internal const string RecordingJson = "recording-result.json";

    internal const string Recorder = "gpu-screen-recorder";

    internal const string RecorderLog = "recorder.log";

    internal const string RecordScreen = "record screen";

    internal const string Saved = "saved";

    internal const string ScreenChoices = "screenChoices";

    internal const string ScreenRecording = "screen-recording";

    internal const string ScreenshotDirectory = "screenshotDirectory";

    internal const string StartButton = "recording-start:start";

    internal const string Stream = "stream=codec_name,width,height";

    internal const string StrokePixels = "strokePixels";

    internal const string TakeSeconds = "takeSeconds";

    internal const string TemporaryFolder = "TMPDIR";

    internal const string Tools = "tools";

    internal const string VideoMp4 = "video.mp4";

    internal const string WirePlumber = "wireplumber";

    internal const string WirePlumberFolder = "wireplumber/wireplumber.conf.d";

    /// <summary>Keeps the private session manager off the machine's real sound, Bluetooth and camera devices: this PipeWire only carries video.</summary>
    internal const string VideoOnly = """
                                      wireplumber.profiles = {
                                        main = {
                                          monitor.alsa = disabled
                                          monitor.alsa-midi = disabled
                                          monitor.bluez = disabled
                                          monitor.bluez-midi = disabled
                                          monitor.libcamera = disabled
                                          monitor.v4l2 = disabled
                                        }
                                      }

                                      """;

    internal const string VideoOnlyConf = "90-video-only.conf";

    internal const string XdphConf = "xdph.conf";

    internal static string PickerScript( string log ) => "#!/bin/sh\necho asked >> " + log + "\nprintf '[SELECTION]r/screen:TEST\\n'\n";

    internal static string RecorderScript( string recorder, string log ) => "#!/bin/sh\nexec " + recorder + " \"$@\" 2>>" + log + "\n";

    internal static string PortalBackendConfiguration( string picker ) => string.Create( CultureInfo.InvariantCulture,
        $"screencopy {{\n  custom_picker_binary = {picker}\n  allow_token_by_default = true\n}}\n" );
}
