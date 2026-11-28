using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using SkiaSharp;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Opens the command palette in the real application and captures the output with grim, as fast as it can, while the palette lands
/// on its thrusters. Snapshots show the landing node while it lands and gone once its smoke clears. Typing straight after opening
/// runs a command, and Escape closes the palette mid-air.
/// </summary>
internal static class PaletteLanding
{
    /// <summary>A folder for every captured frame, outside the evidence folder, for watching the landing as a video.</summary>
    private const string FramesOption = "--frames";

    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.PaletteLanding,
        "Open the command palette and capture it landing on its thrusters.", [ProofOptions.AppOption], [FramesOption], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1920, 1080, cancellation: cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.LandingJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "blackboard" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( "app", [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        var result = new JsonObject( );

        async Task<AppSnapshot> Until( Func<AppSnapshot, bool> condition, string what, double seconds = 8 ) =>
            await app
                .SnapshotUntil( condition, what, seconds, cancellation )
                .ConfigureAwait( false );

        static bool Open( AppSnapshot snapshot ) => snapshot
            .Nodes( PropertyNames.PaletteQuery )
            .Any( );

        static bool Landing( AppSnapshot snapshot ) => snapshot
            .Nodes( PropertyNames.PaletteLanding )
            .Any( );

        static double Top( AppSnapshot snapshot ) => snapshot
            .Nodes( PropertyNames.PaletteQuery )
            .Single( )[PropertyNames.Top]!.GetValue<double>( );

        await Until( snapshot => snapshot
                .Nodes( PropertyNames.StatusPartTools )
                .Any( ), "The overlay showing" )
            .ConfigureAwait( false );

        var before = await overlay
            .Screenshot( ProtocolNames.BeforePng )
            .ConfigureAwait( false );

        // Ctrl+K, then grim as fast as it can until the smoke has long cleared.
        var frames = options.Arguments.Optional( FramesOption ) is { } folder
            ? Directory.CreateDirectory( Path.GetFullPath( folder ) )
                .FullName
            : Directory.CreateDirectory( overlay.Private( "TMPDIR", "frames" ) ).FullName;

        var captured = new List<(string Path, double Milliseconds)>( );
        var paintedBefore = Painted( app.Log );
        var started = Stopwatch.GetTimestamp( );
        var opening = overlay.Chord( PropertyNames.K, "ctrl" );
        while ( Stopwatch.GetElapsedTime( started )
                    .TotalMilliseconds <
                1600 )
        {
            var path = Path.Combine( frames, $"landing-{captured.Count:000}.png" );
            var at = Stopwatch.GetElapsedTime( started ).TotalMilliseconds;

            var grim = await ToolProcess
                .Run( PathNames.Grim, [ToolingTokens.CliOptions.O, "TEST", CliOptions.L, "1", path], overlay.Nested.Root, overlay.Environment,
                    TimeSpan.FromSeconds( 5 ) )
                .ConfigureAwait( false );

            Proof.Require( grim.ExitCode == 0, "grim failed: " + grim.Error );
            captured.Add( (path, at) );
        }

        await opening.ConfigureAwait( false );
        var painted = Painted( app.Log ) - paintedBefore;
        Proof.Require( painted >= 20, $"The application painted only {painted} frames while the palette landed" );
        var landed = await Until( snapshot => Open( snapshot ) && !Landing( snapshot ), "The palette landed", 3 )
            .ConfigureAwait( false );

        var place = Top( landed );
        var panel = landed
            .Nodes( PropertyNames.PalettePanel )
            .Single( );

        await overlay
            .Screenshot( LocalNames.LandedPng )
            .ConfigureAwait( false );

        var moving = Moving( before, captured );
        Proof.Require( moving.Count >= 4, $"Only {moving.Count} captured frames changed from the one before; the landing did not move on screen" );
        var strip = Strip( moving, panel, Path.Combine( overlay.Output, LocalNames.LandingPng ) );
        result[LocalNames.FramesPaintedWhileLanding] = painted;
        result[ProtocolNames.FramesCaptured] = captured.Count;
        result[LocalNames.FramesChanged] = moving.Count;
        result[LocalNames.StripFramesMs] = new JsonArray( [.. strip.Select( frame => JsonValue.Create( Math.Round( frame ) ) )] );

        // A snapshot straight after opening shows the panel above its place, with its thrusters, and they go once it has landed.
        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        await Until( snapshot => !Open( snapshot ), "Escape closing the landed palette" )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.K, "ctrl" )
            .ConfigureAwait( false );

        var early = await app
            .Snapshot( LocalNames.OpeningPng, cancellation )
            .ConfigureAwait( false );

        Proof.Require( Open( early ) && Landing( early ), "The palette must show its thrusters straight after it opens" );
        Proof.Require( Top( early ) <= place, $"The palette opened below its place: {Top( early )} after {place}" );
        result[LocalNames.LandingNodeWhileOpening] = true;
        result[LocalNames.LiftSeenPx] = Math.Round( place - Top( early ), 1 );
        await Until( snapshot => Open( snapshot ) && !Landing( snapshot ), "The thrusters going once it landed", 3 )
            .ConfigureAwait( false );

        result[LocalNames.ThrustersGoOnceLanded] = true;

        // Escape closes it mid-air.
        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        await Until( snapshot => !Open( snapshot ), "Escape closing the palette" )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.K, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        var closed = await Until( snapshot => !Open( snapshot ), "Escape closing the palette mid-air" )
            .ConfigureAwait( false );

        Proof.Require( !Landing( closed ), "The thrusters must go with the palette" );
        result[LocalNames.EscapeClosesMidAir] = true;

        // Typing straight after opening, while it lands, runs the command.
        await overlay
            .Palette( "rectangle tool" )
            .ConfigureAwait( false );

        await Until( snapshot => !Open( snapshot ) &&
                                 snapshot
                                     .Nodes( PropertyNames.StatusPartTools )
                                     .Single( )[PropertyNames.Label]!.GetValue<string>( ) ==
                                 TokenNames.Rectangle, "Typing while it lands choosing the Rectangle" )
            .ConfigureAwait( false );

        result[LocalNames.TypingWhileLandingRunsTheCommand] = true;

        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        return result;
    }

    /// <summary>
    /// The captured frames that differ from the one captured before them, the first from the output before the palette opened. A
    /// landing that stalled on screen leaves one or two.
    /// </summary>
    private static List<(string Path, double Milliseconds)> Moving( string before, List<(string Path, double Milliseconds)> captured )
    {
        var previous = Png.Load( before );
        var moving = new List<(string Path, double Milliseconds)>( );
        foreach ( var frame in captured )
        {
            var image = Png.Load( frame.Path );
            if ( Png.DifferenceBounds( previous, image ) is not null )
            {
                moving.Add( frame );
            }

            previous.Dispose( );
            previous = image;
        }

        previous.Dispose( );

        return moving;
    }

    /// <summary>The frames the application has logged painting so far.</summary>
    private static int Painted( string log ) => log
        .Split( '\n' )
        .Count( line => line.Contains( "[view-frame ", StringComparison.Ordinal ) );

    /// <summary>
    /// Writes up to six frames from the first second of the landing side by side, each cropped to the palette and its smoke, and
    /// returns when each was captured.
    /// </summary>
    private static List<double> Strip( List<(string Path, double Milliseconds)> moving, JsonNode panel, string destination )
    {
        var shown = moving
            .Where( frame => frame.Milliseconds - moving[0].Milliseconds < 1000 )
            .ToList( );

        var count = Math.Min( 6, shown.Count );
        var picked = new List<(string Path, double Milliseconds)>( );
        for ( var index = 0; index < count; index++ )
        {
            picked.Add( shown[count == 1 ? 0 : index * (shown.Count - 1) / (count - 1)] );
        }

        using var first = Png.Load( picked[0].Path );
        var crop = SKRectI.Round( new SKRect( Number( panel, "Left" ) - 140, Number( panel, "Top" ) - 90, Number( panel, "Right" ) + 140,
            Number( panel, "Bottom" ) + 250 ) );

        crop.Intersect( new SKRectI( 0, 0, first.Width, first.Height ) );

        using var strip = new SKBitmap( crop.Width * picked.Count, crop.Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        using ( var canvas = new SKCanvas( strip ) )
        {
            for ( var index = 0; index < picked.Count; index++ )
            {
                using var image = Png.Load( picked[index].Path );
                using var tile = SKImage.FromBitmap( image );
                canvas.DrawImage( tile, crop, SKRect.Create( index * crop.Width, 0, crop.Width, crop.Height ), new SKSamplingOptions( ) );
            }
        }

        using var written = SKImage.FromBitmap( strip );
        using var encoded = written.Encode( SKEncodedImageFormat.Png, 100 );
        File.WriteAllBytes( destination, encoded.ToArray( ) );

        return [.. picked.Select( frame => frame.Milliseconds )];
    }

    private static float Number( JsonNode node, string name ) => ( float ) node[name]!.GetValue<double>( );
}

file static class LocalNames
{
    internal const string EscapeClosesMidAir = "escape_closes_mid_air";

    internal const string FramesChanged = "frames_changed";

    internal const string FramesPaintedWhileLanding = "frames_painted_while_landing";

    internal const string LandedPng = "landed.png";

    internal const string LandingJson = "landing.json";

    internal const string LandingNodeWhileOpening = "landing_node_while_opening";

    internal const string LandingPng = "landing.png";

    internal const string LiftSeenPx = "lift_seen_px";

    internal const string OpeningPng = "opening.png";

    internal const string PaletteLanding = "palette-landing";

    internal const string StripFramesMs = "strip_frames_ms";

    internal const string ThrustersGoOnceLanded = "thrusters_go_once_landed";

    internal const string TypingWhileLandingRunsTheCommand = "typing_while_landing_runs_the_command";
}
