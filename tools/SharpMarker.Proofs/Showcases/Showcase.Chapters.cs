using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using SharpMarker.Tooling;

namespace SharpMarker.Proofs.Showcases;

/// <summary>
/// A recording as chapters, an MP4 and a GIF: a title card, then for each step a card naming it and the footage of that step. A step runs
/// from the end of the caption before it, so its card comes before what it shows.
/// </summary>
internal sealed partial class Showcase
{
    private const int VideoWidth = 1024;

    private const int VideoHeight = 640;

    private const int VideoFps = 30;

    private const int GifFps = 15;

    private const int GifWidth = 800;

    private const double TitleSeconds = 2.8;

    private const double ChapterSeconds = 1.3;

    private const double FadeSeconds = 0.3;

    private const string Background = "0x141b23";

    private const string TextColour = "0xe6edf3";

    private const string MutedColour = "0x8b98a5";

    private const string AccentColour = "0x6cb6ff";

    private const string StepSeparator = "  /  ";

    /// <summary>Chapter showcases record at 5/4, so the overlay's small chrome reads at GIF size.</summary>
    private const double ChapterScale = 1.25;

    private sealed record Step( string Keys, string Text, double Start, double End );

    private Task<JsonObject> Finish( string output, string name ) => ShowcaseChapters.Contains( name )
        ? EncodeChapters( output, name, ShowcaseChapters.Title( name ), ShowcaseChapters.Subtitle( name ) )
        : Encode( output, name );

    /// <summary>A node's centre in the output's pixels: the overlay lays out in logical units, the virtual pointer moves in pixels.</summary>
    private static (int X, int Y) Pixels( JsonNode node )
    {
        var (x, y) = OwnedOverlay.Center( node );

        return (( int ) Math.Round( x * ChapterScale ), ( int ) Math.Round( y * ChapterScale ));
    }

    /// <summary>Waits for the first node with <paramref name="key"/> and returns it.</summary>
    private async Task<JsonObject> NodeOf( string key, Func<JsonObject, bool>? match = null )
    {
        var snapshot = await Until( snapshot => snapshot
            .Nodes( key )
            .Any( node => match?.Invoke( node ) ?? true ), "The overlay's " + key )
            .ConfigureAwait( false );

        return snapshot
            .Nodes( key )
            .First( node => match?.Invoke( node ) ?? true );
    }

    internal async Task ClickAt( JsonObject node )
    {
        var (x, y) = Pixels( node );
        await Move( x, y )
            .ConfigureAwait( false );

        await overlay
            .Point( "down\nup", cancellation )
            .ConfigureAwait( false );
    }

    private async Task<JsonObject> EncodeChapters( string output, string name, string title, string subtitle )
    {
        Proof.Require( recorder.Frames.Count >= 2, "A showcase needs at least two captured frames." );
        var recorded = recorder.Frames[^1].Completed;
        var duration = recorded - _begin;
        var steps = Steps( duration );
        Proof.Require( steps.Count > 0, "A chaptered showcase needs captioned steps." );

        await WriteFramesConcat( output, recorded )
            .ConfigureAwait( false );

        var regular = await FontFile( LocalNames.RegularFont )
            .ConfigureAwait( false );

        var bold = await FontFile( LocalNames.BoldFont )
            .ConfigureAwait( false );

        await Ffmpeg( output, [
                LocalNames.F, LocalNames.Concat, LocalNames.Safe, "0", LocalNames.I, LocalNames.FramesConcat, LocalNames.Vf,
                FormattableString.Invariant(
                    $"scale={VideoWidth}:{VideoHeight}:flags=lanczos,setsar=1,trim=start={_begin:F6},setpts=PTS-STARTPTS,fps={VideoFps}" ),
                .. Mp4Options, LocalNames.BodyMp4
            ] )
            .ConfigureAwait( false );

        var graph = await ChapterGraph( output, steps, title, subtitle, regular, bold )
            .ConfigureAwait( false );

        var movie = name + LocalNames.Mp4;
        await Ffmpeg( output, [LocalNames.I, LocalNames.BodyMp4, LocalNames.FilterComplex, graph, LocalNames.Map, "[v]", .. Mp4Options, movie] )
            .ConfigureAwait( false );

        var gif = name + LocalNames.Gif;
        await GifFrom( output, movie, gif, name == ProtocolNames.MarkdownLists ? MarkdownListsShowcase.GifFramesPerSecond : GifFps )
            .ConfigureAwait( false );

        if ( name == ProtocolNames.MarkdownLists )
        {
            var bytes = new FileInfo( Path.Combine( output, gif ) ).Length;
            Proof.Require( bytes < MarkdownListsShowcase.MaximumGifBytes, $"The GIF is {bytes} bytes; the limit is {MarkdownListsShowcase.MaximumGifBytes}." );
        }

        return new JsonObject
        {
            [LocalNames.Mp4Key] = movie,
            [LocalNames.GifKey] = gif,
            [LocalNames.GifBytes] = new FileInfo( Path.Combine( output, gif ) ).Length,
            [LocalNames.SceneSeconds] = duration,
            [ProtocolNames.FramesCaptured] = recorder.Frames.Count,
            [LocalNames.Steps] = new JsonArray( [.. steps.Select( step => ( JsonNode ) new JsonObject
            {
                [LocalNames.Keys] = step.Keys,
                [LocalNames.Text] = step.Text,
                [LocalNames.Start] = step.Start,
                [LocalNames.End] = step.End
            } )] )
        };
    }

    private static string[] Mp4Options => ["-c:v", "libx264", "-preset", "medium", "-crf", "18", "-pix_fmt", "yuv420p", "-movflags", "+faststart"];

    /// <summary>Each captioned run of frames, from the end of the caption before it, in seconds since the scene began.</summary>
    private List<Step> Steps( double duration )
    {
        var steps = new List<Step>( );
        var previous = 0.0;
        for ( var index = 0; index < recorder.Frames.Count; index++ )
        {
            var text = recorder.Frames[index].Caption;
            while ( index + 1 < recorder.Frames.Count && recorder.Frames[index + 1].Caption == text )
            {
                index++;
            }

            var end = index + 1 < recorder.Frames.Count ? recorder.Frames[index + 1].Started - _begin : duration;
            if ( text.Length == 0 || end <= previous )
            {
                continue;
            }

            var parts = text.Split( StepSeparator, 2 );
            steps.Add( new( parts[0], parts.Length > 1 ? parts[1] : "", previous, end ) );
            previous = end;
        }

        return steps;
    }

    /// <summary>The title card, then a card naming each step followed by the footage of that step.</summary>
    private async Task<string> ChapterGraph( string output, List<Step> steps, string title, string subtitle, string regular, string bold )
    {
        var brand = await TextFile( output, "title-brand", LocalNames.Brand )
            .ConfigureAwait( false );

        var large = await TextFile( output, "title-title", title )
            .ConfigureAwait( false );

        var small = await TextFile( output, "title-subtitle", subtitle )
            .ConfigureAwait( false );

        var graph = new StringBuilder( Card( TitleSeconds, brand, large, small, regular, bold, "t" ) );
        graph.Append( CultureInfo.InvariantCulture, $"[0:v]split={steps.Count}" );
        for ( var index = 0; index < steps.Count; index++ )
        {
            graph.Append( CultureInfo.InvariantCulture, $"[b{index}]" );
        }

        graph.Append( ';' );
        var order = new StringBuilder( "[t]" );
        for ( var index = 0; index < steps.Count; index++ )
        {
            graph.Append( await StepCards( output, steps, index, regular, bold )
                .ConfigureAwait( false ) );

            order.Append( CultureInfo.InvariantCulture, $"[c{index}][p{index}]" );
        }

        return graph
            .Append( order )
            .Append( CultureInfo.InvariantCulture, $"concat=n={steps.Count * 2 + 1}:v=1:a=0[v]" )
            .ToString( );
    }

    /// <summary>Step <paramref name="index"/>'s card and its footage, labelled c and p with its number.</summary>
    private async Task<string> StepCards( string output, List<Step> steps, int index, string regular, string bold )
    {
        var step = steps[index];
        var number = await TextFile( output, "chapter-number-" + index, FormattableString.Invariant( $"{index + 1} / {steps.Count}" ) )
            .ConfigureAwait( false );

        var text = await TextFile( output, "chapter-text-" + index, step.Text )
            .ConfigureAwait( false );

        var keys = await TextFile( output, "chapter-keys-" + index, step.Keys )
            .ConfigureAwait( false );

        var footage = FormattableString.Invariant(
            $"[b{index}]trim=start={step.Start:F3}:end={step.End:F3},setpts=PTS-STARTPTS,setsar=1,format=yuv420p[p{index}];" );

        return Card( ChapterSeconds, number, text, keys, regular, bold, FormattableString.Invariant( $"c{index}" ) ) + footage;
    }

    /// <summary>A plain card: a small line, a large one and a line in the accent colour, fading in and out.</summary>
    private static string Card( double seconds, string small, string large, string accent, string regular, string bold, string label ) =>
        FormattableString.Invariant( $"color=c={Background}:s={VideoWidth}x{VideoHeight}:r={VideoFps}:d={seconds:F2}," ) +
        FormattableString.Invariant( $"drawtext=fontfile={regular}:textfile={small}:expansion=none:fontcolor={MutedColour}:fontsize=22:x=(w-tw)/2:y=h/2-90," ) +
        FormattableString.Invariant( $"drawtext=fontfile={bold}:textfile={large}:expansion=none:fontcolor={TextColour}:fontsize=46:x=(w-tw)/2:y=h/2-40," ) +
        FormattableString.Invariant( $"drawtext=fontfile={bold}:textfile={accent}:expansion=none:fontcolor={AccentColour}:fontsize=28:x=(w-tw)/2:y=h/2+40," ) +
        FormattableString.Invariant( $"fade=t=in:st=0:d={FadeSeconds:F2},fade=t=out:st={seconds - FadeSeconds:F2}:d={FadeSeconds:F2}," ) +
        FormattableString.Invariant( $"setsar=1,format=yuv420p[{label}];" );

    private async Task GifFrom( string output, string movie, string gif, int rate )
    {
        var scale = FormattableString.Invariant( $"fps={rate},scale={GifWidth}:-1:flags=lanczos" );
        await Ffmpeg( output, [LocalNames.I, movie, LocalNames.Vf, scale + ",palettegen=stats_mode=diff", "-frames:v", "1", LocalNames.GifPalette] )
            .ConfigureAwait( false );

        await Ffmpeg( output, [
                LocalNames.I, movie, LocalNames.I, LocalNames.GifPalette, LocalNames.FilterComplex,
                scale + "[x];[x][1:v]paletteuse=dither=sierra2_4a:diff_mode=rectangle", "-loop", "0", gif
            ] )
            .ConfigureAwait( false );
    }

    private async Task<string> TextFile( string output, string name, string text )
    {
        var file = name + LocalNames.Txt;
        await File
            .WriteAllTextAsync( Path.Combine( output, file ), text, cancellation )
            .ConfigureAwait( false );

        return file;
    }

    private async Task<string> FontFile( string pattern )
    {
        var result = await ToolProcess
            .Run( LocalNames.FcMatch, ["-f", "%{file}", pattern], Environment.CurrentDirectory, timeout: TimeSpan.FromSeconds( 10 ),
                cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( result.ExitCode == 0 && File.Exists( result.Output ), "fc-match found no font for " + pattern );

        return result.Output;
    }
}

file static class LocalNames
{
    internal const string Brand = "Wayscriber";

    internal const string RegularFont = "sans";

    internal const string BoldFont = "sans:bold";

    internal const string FcMatch = "fc-match";

    internal const string BodyMp4 = "body.mp4";

    internal const string GifPalette = "gif-palette.png";

    internal const string FramesConcat = "frames.concat";

    internal const string Mp4 = ".mp4";

    internal const string Gif = ".gif";

    internal const string Txt = ".txt";

    internal const string F = "-f";

    internal const string I = "-i";

    internal const string Vf = "-vf";

    internal const string Map = "-map";

    internal const string Safe = "-safe";

    internal const string Concat = "concat";

    internal const string FilterComplex = "-filter_complex";

    internal const string Mp4Key = "mp4";

    internal const string GifKey = "gif";

    internal const string GifBytes = "gif_bytes";

    internal const string Steps = "steps";

    internal const string Keys = "keys";

    internal const string SceneSeconds = "scene_seconds";

    internal const string Text = "text";

    internal const string Start = "start";

    internal const string End = "end";
}
