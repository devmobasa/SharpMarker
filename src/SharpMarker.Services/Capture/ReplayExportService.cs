using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Replay;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;
using SharpMarker.Services.Processes;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Capture;

/// <summary>The saved replay's path, and what to say.</summary>
public sealed record ReplaySaved( string? Path, WorkerNotice Notice );

/// <summary>
/// Renders a replay on a worker and pipes it to ffmpeg, one frame in memory at a time, into a temporary file beside the target that takes its name only when
/// finished. ffmpeg is optional: a machine without it gets a notice saying so, and so does one whose ffmpeg has no encoder for an MP4.
/// </summary>
public sealed class ReplayExportService( IProcessRunner runner, CaptureFileSaver? saver = null, string encoder = ReplayExportService.Encoder )
{
    internal const string Encoder = "ffmpeg";

    /// <summary>How the name of a replay's temporary file begins, beside the file it becomes.</summary>
    internal const string TemporaryPrefix = LocalNames.Temporary;

    private const int BytesPerPixel = 4;

    private const int MostErrorCharacters = 200;

    /// <summary>A fade reaches a quarter of a second to each side of a page change.</summary>
    private const float FadesPerSecondSide = 4;

    /// <summary>The fewest frames a fade takes on each side, or at a slow rate it would be one flash of colour.</summary>
    private const float ShortestFadeFrames = 2;

    private const float FadedSampleAmount = 0.5f;

    private static readonly TimeSpan EncodeDeadline = TimeSpan.FromMinutes( 15 );

    public async Task<ReplaySaved> SaveAsync( SaveReplay request, CaptureConfig capture, Func<AssetId, ReadOnlyMemory<byte>?> assets, InkColors? colors,
        Action<int, int>? progress, CancellationToken stop )
    {
        var directory = CaptureFileSaver.PrepareDirectory( capture.ScreenshotDirectory );
        CaptureTemporaries.Collect( directory, DateTimeOffset.Now, FileOperations.Exports );
        var suffix = request.Format == ReplayFormat.Gif ? TokenNames.Gif : TokenNames.Mp4;

        var unique = Guid
            .NewGuid( )
            .ToString( ConfigTokens.GuidFormats.Compact );

        // Saved replays always have extensions, so cleanup can tell this work file from any filename template's export.
        var temporary = Path.Combine( directory, LocalNames.Temporary + unique );
        var plan = ReplayPlan.For( request.View.Size, request.StepMilliseconds, request.Format, request.Options );
        try
        {
            Task Feed( Stream input, CancellationToken token ) =>
                Task.Run( ( ) => WriteFrames( input, request, plan, assets, colors, progress, token ), token );

            var result = await EncodeAsync( plan.Commands( request.Format, temporary ), Feed, stop )
                .ConfigureAwait( false );

            stop.ThrowIfCancellationRequested( );
            if ( !result.Success )
            {
                return new( null, Failure( result, request.Format ) );
            }

            return Published( request, capture, directory, suffix, temporary );
        }
        finally
        {
            File.Delete( temporary );
        }
    }

    /// <summary>
    /// Runs the commands in turn until one gets past its encoder, and returns that run, or the last when none does. Every run is fed all
    /// frames from the start, as a refused one may have taken some.
    /// </summary>
    private async Task<ProcessResult> EncodeAsync( ImmutableArray<ImmutableArray<string>> commands, Func<Stream, CancellationToken, Task> feed,
        CancellationToken stop )
    {
        var limits = new ProcessLimits( EncodeDeadline, Lifetime: ChildLifetime.Owned );

        Task<ProcessResult> Run( ImmutableArray<string> command ) => runner.RunAsync( encoder, command, limits, cancellationToken: stop, feed: feed );

        var result = await Run( commands[0] )
            .ConfigureAwait( false );

        foreach ( var command in commands.Skip( 1 ) )
        {
            if ( !ReplayVideoEncoder.IsUnusable( result ) )
            {
                break;
            }

            result = await Run( command )
                .ConfigureAwait( false );
        }

        return result;
    }

    /// <summary>The replay under its name; one whose folder was not confirmed on disk is saved all the same, with a warning.</summary>
    private ReplaySaved Published( SaveReplay request, CaptureConfig capture, string directory, string suffix, string temporary )
    {
        var name = new CaptureName( request.Name, request.Board, request.PageName );
        var unconfirmed = new FixedWorkerNotice( WorkerNoticeId.ReplaySavedUnconfirmed );
        var saved = (saver ?? new( )).Publish( directory, capture.PdfFilenameTemplate, name, suffix, temporary, DateTimeOffset.Now, unconfirmed );

        return saved switch
        {
            CaptureFileResult.Published confirmed => new( confirmed.Path, new CaptureSavedNotice( Path.GetFileName( confirmed.Path ) ) ),
            CaptureFileResult.PublishedUnconfirmed warning => new( warning.Path, warning.Warning ),
            CaptureFileResult.NotPublished failed => new( null, failed.Failure ),
            null => throw new InvalidOperationException( )
        };
    }

    private static WorkerNotice Failure( ProcessResult result, ReplayFormat format )
    {
        if ( result.Failure == ProcessFailure.Start )
        {
            return new FixedWorkerNotice( WorkerNoticeId.FfmpegMissing );
        }

        if ( format == ReplayFormat.Mp4 && ReplayVideoEncoder.IsUnusable( result ) )
        {
            return new FixedWorkerNotice( WorkerNoticeId.VideoEncoderMissing );
        }

        var error = result
            .Error.Split( '\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries )
            .LastOrDefault( ) ?? result.Failure?.ToString( ) ?? "";

        return new ReplayEncodeFailedNotice( error[..Math.Min( error.Length, MostErrorCharacters )] );
    }

    /// <summary>
    /// The frames in order, each held for its step, and the last for the plan's hold; a drawing is rendered once, however long it stays. All of it stays on one
    /// thread, as the text engine belongs to the thread that made it, so a pipe that fills blocks here and never moves the work to another thread.
    /// </summary>
    internal static void WriteFrames( Stream output, SaveReplay request, ReplayPlan plan, Func<AssetId, ReadOnlyMemory<byte>?> assets, InkColors? colors,
        Action<int, int>? progress, CancellationToken stop )
    {
        var metadata = request.Snapshot.Document.Assets;
        using var text = new SkiaTextLayoutEngine( );
        var frame = new byte[plan.Width * plan.Height * BytesPerPixel];
        var faded = new byte[frame.Length];
        var cuts = PageCuts( request, plan );
        var video = 0;

        void Paint( Scene drawing )
        {
            var backdrop = request.Snapshot.Document.BackdropOf( drawing );
            var view = request.PageViews.GetValueOrDefault( drawing.Id, request.View );
            var pixels = DocumentRaster.RenderPixels( drawing, backdrop, view, plan.Width, plan.Height, plan.Scale, assets,
                id => metadata.GetValueOrDefault( id ), stop: stop, colors: colors, text: text );

            Copy( pixels, frame, plan );
            Finish( frame, BackgroundOf( request ) );
        }

        for ( var sample = 0; sample < plan.PaletteDrawings.Length; sample++ )
        {
            stop.ThrowIfCancellationRequested( );
            Paint( request.Frames[plan.PaletteDrawings[sample]] );

            // Every other sample carries the fade's colour, so the palette has what a fade passes through.
            var fades = cuts.Length > 0 && sample % 2 == 1;
            output.Write( fades ? Faded( frame, faded, Shade( request ), FadedSampleAmount ) : frame );
        }

        for ( var index = 0; index < plan.Steps.Length; index++ )
        {
            stop.ThrowIfCancellationRequested( );
            Scene? painted = null;
            for ( var copy = 0; copy < plan.Copies[index]; copy++ )
            {
                var drawing = Staged( request, plan, index, copy );
                if ( !ReferenceEquals( drawing, painted ) )
                {
                    Paint( drawing );
                    painted = drawing;
                }

                var amount = FadeAt( video, cuts, plan.FramesPerSecond );
                output.Write( amount > 0 ? Faded( frame, faded, Shade( request ), amount ) : frame );
                video++;
            }

            progress?.Invoke( index + 1, plan.Steps.Length );
        }
    }

    /// <summary>What a video frame of a drawing shows: the drawing, with its next step's strokes grown as far as that frame has come.</summary>
    private static Scene Staged( SaveReplay request, ReplayPlan plan, int index, int copy )
    {
        var at = plan.Steps[index];
        var drawing = request.Frames[at];
        var lead = index == 0 ? plan.LeadFrames : 0;
        if ( !request.Options.AnimateStrokes || copy <= lead || at + 1 >= request.Frames.Length || request.Jumps.Contains( at ) )
        {
            return drawing;
        }

        return ReplayFrames.Between( drawing, request.Frames[at + 1], (copy - lead) / ( float ) (plan.Copies[index] - lead) );
    }

    /// <summary>The video frames where a new page starts, when the options ask for a fade.</summary>
    private static int[] PageCuts( SaveReplay request, ReplayPlan plan )
    {
        var cuts = new List<int>( );
        if ( request.Options.Transition == ReplayPageTransition.HardCut )
        {
            return [];
        }

        var video = 0;
        for ( var index = 1; index < plan.Steps.Length; index++ )
        {
            video += plan.Copies[index - 1];
            if ( request.Frames[plan.Steps[index]].Id != request.Frames[plan.Steps[index - 1]].Id )
            {
                cuts.Add( video );
            }
        }

        return [.. cuts];
    }

    /// <summary>How faded a video frame is: fully at a page change, and clear a quarter of a second to either side.</summary>
    private static float FadeAt( int video, int[] cuts, int rate )
    {
        var reach = MathF.Max( ShortestFadeFrames, rate / FadesPerSecondSide );
        var nearest = float.MaxValue;
        foreach ( var cut in cuts )
        {
            nearest = MathF.Min( nearest, MathF.Abs( video - cut ) );
        }

        return MathF.Max( 0, 1 - nearest / reach );
    }

    private static byte Shade( SaveReplay request ) => request.Options.Transition == ReplayPageTransition.FadeBlack ? byte.MinValue : byte.MaxValue;

    /// <summary>The frame mixed towards a shade, into a second buffer: the frame itself may show again unfaded.</summary>
    private static byte[] Faded( byte[] frame, byte[] faded, byte shade, float amount )
    {
        var keep = 1 - amount;
        var towards = shade * amount;
        for ( var index = 0; index < frame.Length; index += BytesPerPixel )
        {
            faded[index] = ( byte ) (frame[index] * keep + towards);
            faded[index + 1] = ( byte ) (frame[index + 1] * keep + towards);
            faded[index + 2] = ( byte ) (frame[index + 2] * keep + towards);
            faded[index + 3] = ( byte ) (frame[index + 3] * keep + byte.MaxValue * amount);
        }

        return faded;
    }

    /// <summary>What shows through a live page: only a GIF can leave it transparent.</summary>
    private static ReplayLivePage BackgroundOf( SaveReplay request )
    {
        if ( request.Format == ReplayFormat.Mp4 && request.Options.LivePage == ReplayLivePage.Transparent )
        {
            return ReplayLivePage.White;
        }

        return request.Options.LivePage;
    }

    /// <summary>The picture, cut to the plan's even size.</summary>
    private static void Copy( RasterPixels pixels, byte[] frame, ReplayPlan plan )
    {
        var stride = plan.Width * BytesPerPixel;
        for ( var row = 0; row < plan.Height; row++ )
        {
            pixels.Bgra
                .Span
                .Slice( row * pixels.Width * BytesPerPixel, stride )
                .CopyTo( frame.AsSpan( row * stride ) );
        }
    }

    /// <summary>Lays premultiplied pixels on the background, or for a transparent one makes them the plain colours the encoder reads.</summary>
    private static void Finish( byte[] frame, ReplayLivePage background )
    {
        for ( var index = 0; index < frame.Length; index += BytesPerPixel )
        {
            var coverage = frame[index + 3];
            if ( coverage == byte.MaxValue )
            {
                continue;
            }

            if ( background == ReplayLivePage.Transparent )
            {
                Unpremultiply( frame, index, coverage );

                continue;
            }

            var white = background == ReplayLivePage.White ? ( byte ) (byte.MaxValue - coverage) : ( byte ) 0;
            frame[index] += white;
            frame[index + 1] += white;
            frame[index + 2] += white;
            frame[index + 3] = byte.MaxValue;
        }
    }

    private static void Unpremultiply( byte[] frame, int index, byte coverage )
    {
        if ( coverage == 0 )
        {
            return;
        }

        for ( var channel = index; channel < index + 3; channel++ )
        {
            frame[channel] = ( byte ) Math.Min( byte.MaxValue, frame[channel] * byte.MaxValue / coverage );
        }
    }
}

file static class LocalNames
{
    internal const string Temporary = ".replay.tmp-";
}
