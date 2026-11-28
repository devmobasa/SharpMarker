using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Showcases;

internal sealed partial class Showcase
{
    private async Task<JsonObject> Encode( string output, string name )
    {
        Proof.Require( recorder.Frames.Count >= 2, "A showcase needs at least two captured frames." );
        var recorded = recorder.Frames[^1].Completed;
        var elapsed = recorded - _begin;
        var realTime = name == ProtocolNames.CommandPalette;
        var duration = realTime ? elapsed : 14;
        var factor = realTime ? 1 : duration / elapsed;
        var rate = realTime ? 25 : 12;
        Proof.Require( duration is >= 8 and <= 15, "A showcase must last between 8 and 15 seconds." );
        await WriteFramesConcat( output, recorded )
            .ConfigureAwait( false );

        var filters = new StringBuilder( );
        filters.Append( "scale=1024:640:flags=lanczos,pad=1024:700:0:0:color=0x141b23" );
        var captions = await WriteCaptionFilters( output, filters, factor, duration )
            .ConfigureAwait( false );

        filters.Append( CultureInfo.InvariantCulture, $",trim=start={_begin:F6},setpts={factor:F9}*(PTS-STARTPTS),fps={rate}" );
        await File
            .WriteAllTextAsync( Path.Combine( output, LocalNames.PaletteFilter ), filters + ",palettegen=stats_mode=diff", cancellation )
            .ConfigureAwait( false );

        await Ffmpeg( output, [
                LocalNames.F, "concat", LocalNames.Safe, "0", LocalNames.I, LocalNames.FramesConcat, "-filter_complex", filters + ",palettegen=stats_mode=diff",
                "-frames:v", "1", ProtocolNames.PalettePng
            ] )
            .ConfigureAwait( false );

        var gifFilter = "[0:v]" + filters + "[video];[video][1:v]paletteuse=dither=sierra2_4a:diff_mode=rectangle";
        await File
            .WriteAllTextAsync( Path.Combine( output, LocalNames.GifFilter ), gifFilter, cancellation )
            .ConfigureAwait( false );

        await Ffmpeg( output, [
                LocalNames.F, "concat", LocalNames.Safe, "0", LocalNames.I, LocalNames.FramesConcat, LocalNames.I, ProtocolNames.PalettePng,
                "-filter_complex", gifFilter, LocalNames.T, duration.ToString( LocalNames.F6, CultureInfo.InvariantCulture ), LocalNames.Loop, "0",
                name + LocalNames.Gif
            ] )
            .ConfigureAwait( false );

        var bytes = new FileInfo( Path.Combine( output, name + LocalNames.Gif ) ).Length;
        Proof.Require( bytes < 4_000_000, $"The GIF is {bytes} bytes; simplify the recording to stay below 4 MB." );

        return new JsonObject
        {
            [LocalNames.PropertyNamesGif] = name + LocalNames.Gif,
            [LocalNames.Bytes] = bytes,
            [PropertyNames.Width] = 1024,
            [ToolingTokens.PropertyNames.Height] = 700,
            [LocalNames.DurationSeconds] = duration,
            [LocalNames.TargetCaptureFps] = realTime ? 30 : 12,
            [LocalNames.EncodedFps] = rate,
            [LocalNames.CaptionsBoundToSourceFrames] = true,
            [ProtocolNames.FramesCaptured] = recorder.Frames.Count,
            [LocalNames.RecordingSeconds] = recorded,
            [LocalNames.PrerollSeconds] = _begin,
            [LocalNames.SceneSeconds] = elapsed,
            [LocalNames.PlaybackTimeFactor] = factor,
            [LocalNames.Captions] = captions
        };
    }

    /// <summary>The frames in capture order, each held until the next one began, for ffmpeg's concat demuxer.</summary>
    private async Task WriteFramesConcat( string output, double recorded )
    {
        var concat = new StringBuilder( );
        for ( var index = 0; index < recorder.Frames.Count; index++ )
        {
            var frame = recorder.Frames[index];
            var next = index + 1 < recorder.Frames.Count ? recorder.Frames[index + 1].Started : recorded;
            concat.Append( CultureInfo.InvariantCulture,
                $"file 'frames/{frame.File}'\noption framerate 1000\nduration {Math.Max( 0.001, next - frame.Started ):F6}\n" );
        }

        concat
            .Append( "file 'frames/" )
            .Append( recorder.Frames[^1].File )
            .Append( "'\noption framerate 1000\n" );

        await File
            .WriteAllTextAsync( Path.Combine( output, LocalNames.FramesConcat ), concat.ToString( ), cancellation )
            .ConfigureAwait( false );
    }

    private async Task<JsonArray> WriteCaptionFilters( string output, StringBuilder filters, double factor, double duration )
    {
        var captions = new JsonArray( );
        for ( var index = 0; index < recorder.Frames.Count; index++ )
        {
            var first = index;
            var text = recorder.Frames[index].Caption;
            while ( index + 1 < recorder.Frames.Count && recorder.Frames[index + 1].Caption == text )
            {
                index++;
            }

            var start = Math.Max( 0, (recorder.Frames[first].Started - _begin) * factor );
            var end = index + 1 < recorder.Frames.Count ? (recorder.Frames[index + 1].Started - _begin) * factor : duration;
            if ( text.Length == 0 || end <= 0 )
            {
                continue;
            }

            var file = LocalNames.Caption + captions.Count.ToString( ValueFormats.Value00, CultureInfo.InvariantCulture ) + LocalNames.Txt;
            await File
                .WriteAllTextAsync( Path.Combine( output, file ), text, cancellation )
                .ConfigureAwait( false );

            // Bind text to source frame numbers before trim, speed changes or output-rate resampling.
            filters.Append( CultureInfo.InvariantCulture,
                $",drawtext=textfile={file}:expansion=none:fontcolor=0xe6edf3:fontsize=22:x=(w-tw)/2:y=660:enable='between(n,{first},{index})'" );

            captions.Add( new JsonObject
            {
                [LocalNames.Start] = start,
                [LocalNames.End] = end,
                [PropertyNames.Text] = text,
                [LocalNames.FirstFrame] = first,
                [LocalNames.LastFrame] = index
            } );
        }

        return captions;
    }

    private async Task Ffmpeg( string output, string[] arguments )
    {
        var result = await ToolProcess
            .Run( LocalNames.Ffmpeg, [
                "-hide_banner", LocalNames.Loglevel, "error", LocalNames.Y, LocalNames.Threads, "2",
                "-filter_complex_threads", "2", .. arguments
            ], output, timeout: TimeSpan.FromMinutes( 2 ), cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( result.ExitCode == 0, "GIF encoding failed: " + result.Error );
    }
}

file static class LocalNames
{
    internal const string Bytes = "bytes";

    internal const string Caption = "caption-";

    internal const string Captions = "captions";

    internal const string CaptionsBoundToSourceFrames = "captions_bound_to_source_frames";

    internal const string DurationSeconds = "duration_seconds";

    internal const string EncodedFps = "encoded_fps";

    internal const string End = "end";

    internal const string F = "-f";

    internal const string F6 = "F6";

    internal const string Ffmpeg = "ffmpeg";

    internal const string FirstFrame = "first_frame";

    internal const string FramesConcat = "frames.concat";

    internal const string Gif = ".gif";

    internal const string GifFilter = "gif.filter";

    internal const string I = "-i";

    internal const string LastFrame = "last_frame";

    internal const string Loglevel = "-loglevel";

    internal const string Loop = "-loop";

    internal const string PaletteFilter = "palette.filter";

    internal const string PlaybackTimeFactor = "playback_time_factor";

    internal const string PrerollSeconds = "preroll_seconds";

    internal const string PropertyNamesGif = "gif";

    internal const string RecordingSeconds = "recording_seconds";

    internal const string Safe = "-safe";

    internal const string SceneSeconds = "scene_seconds";

    internal const string Start = "start";

    internal const string T = "-t";

    internal const string TargetCaptureFps = "target_capture_fps";

    internal const string Threads = "-threads";

    internal const string Txt = ".txt";

    internal const string Y = "-y";
}
