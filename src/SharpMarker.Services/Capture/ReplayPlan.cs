using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Services.Capture;

/// <summary>A replay as a video: its even size, its rate, which drawings it shows, and for how many video frames each one stays.</summary>
public sealed partial record ReplayPlan(
    int Width, int Height, float Scale, int FramesPerSecond, ImmutableArray<int> Steps, ImmutableArray<int> Copies, int LeadFrames,
    ImmutableArray<int> PaletteDrawings )
{
    private const int LongestVideoSide = 1920;

    private const int LongestGifSide = 960;

    private const int SlowestRate = 5;

    /// <summary>The slowest rate a growing stroke still looks like drawing at, and a fade like a fade.</summary>
    private const int AnimatedRate = 15;

    private const int FastestVideoRate = 30;

    private const int FastestGifRate = 15;

    private const int MostFrames = 3000;

    private const int MillisecondsPerSecond = 1000;

    private const float FullHdHeight = 1080;

    private const float HdHeight = 720;

    private const float QuarterHeight = 540;

    /// <summary>How many drawings a GIF's palette is built from, which is few enough to send ahead of the frames.</summary>
    private const int MostPaletteDrawings = 16;

    public int Frames => Copies.Sum( );

    /// <summary>The plan for a replay with one step for each drawing but the last, which only holds.</summary>
    public static ReplayPlan For( Size2 view, ImmutableArray<int> stepMilliseconds, ReplayFormat format, ReplayFileOptions options )
    {
        var scale = ScaleFor( view, format, options.Size );
        var fastest = format == ReplayFormat.Gif ? FastestGifRate : FastestVideoRate;
        var slowest = options.AnimateStrokes || options.Transition != ReplayPageTransition.HardCut ? AnimatedRate : SlowestRate;
        var rate = Math.Clamp( MillisecondsPerSecond / Math.Max( 1, stepMilliseconds.Min( ) ), slowest, fastest );
        var (shown, copies) = Sampled( stepMilliseconds, rate );

        return new( Even( view.Width * scale ), Even( view.Height * scale ), scale, rate, shown, Held( copies, rate, options ),
            options.HoldFirstSeconds * rate, PaletteSamples( stepMilliseconds.Length + 1, format ) );
    }

    /// <summary>Encoders refuse an odd size; the last row or column is cut.</summary>
    private static int Even( float side ) => Math.Max( 2, ( int ) MathF.Round( side, MidpointRounding.AwayFromZero ) & ~1 );

    /// <summary>The drawings a GIF's palette is built from, spread across the replay and ending on the last; a video needs none.</summary>
    private static ImmutableArray<int> PaletteSamples( int drawings, ReplayFormat format )
    {
        if ( format != ReplayFormat.Gif )
        {
            return [];
        }

        var samples = Math.Min( drawings, MostPaletteDrawings );

        return [.. Enumerable.Range( 0, samples ).Select( index => index * (drawings - 1) / (samples - 1) )];
    }

    /// <summary>
    /// One palette for the whole file, built from sample drawings sent ahead of the frames and cut off before they show. The same colours frame after frame
    /// let a GIF store only what changed, and with the samples first the encoder holds no frames waiting for it. A colour stays free for what shows through.
    /// </summary>
    private string GifFilter( )
    {
        var samples = PaletteDrawings.Length.ToString( CultureInfo.InvariantCulture );

        return "[0:v]split[samples][stream];" +
               "[samples]trim=end_frame=" + samples + ",palettegen=stats_mode=full:reserve_transparent=1[palette];" +
               "[stream]trim=start_frame=" + samples + ",setpts=PTS-STARTPTS[frames];" +
               "[frames][palette]paletteuse=dither=sierra2_4a:diff_mode=rectangle:alpha_threshold=128";
    }

    /// <summary>
    /// ffmpeg's command lines to try in turn, one for each encoder that can make the format. Each reads raw frames from its input and names
    /// the output format even for an extensionless work file.
    /// </summary>
    internal ImmutableArray<ImmutableArray<string>> Commands( ReplayFormat format, string output )
    {
        var size = string.Create( CultureInfo.InvariantCulture, $"{Width}x{Height}" );
        var rate = FramesPerSecond.ToString( CultureInfo.InvariantCulture );
        string[] input =
        [
            "-hide_banner", "-loglevel", "error", "-y", "-f", "rawvideo", "-pix_fmt", "bgra", "-s", size, "-r", rate, "-i", "pipe:0"
        ];

        if ( format == ReplayFormat.Gif )
        {
            return [[.. input, "-filter_complex", GifFilter( ), "-f", "gif", output]];
        }

        string[] file = ["-pix_fmt", "yuv420p", "-movflags", "+faststart", "-f", "mp4", output];

        return [.. ReplayVideoEncoder.InOrder.Select( encoder => Command( input, encoder, file ) )];
    }

    private static ImmutableArray<string> Command( string[] input, ReplayVideoEncoder encoder, string[] file ) =>
        [.. input, "-c:v", encoder.Name, .. encoder.Quality, .. file];
}
