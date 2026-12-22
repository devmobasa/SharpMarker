using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Capture;
using SkiaSharp;
using ConfigTokens = SharpMarker.Config.TokenNames;
using ImageFormats = SharpMarker.Services.TokenNames;

namespace SharpMarker.DesktopPreview;

internal interface IPreviewImageClipboard
{
    Task WritePngAsync( ReadOnlyMemory<byte> png, CancellationToken stop );
}

/// <summary>Portable rendering and durable naming, with an injected native clipboard.</summary>
internal sealed partial class PreviewExportService( IPreviewImageClipboard clipboard, string? home = null, CaptureRecents? recents = null,
    string? reportProfile = null, PreviewFailures? failures = null )
{
    private readonly PreviewFailures _failures = failures ?? new( );

    internal CaptureRecents? RecentCaptures { get; } = recents;

    /// <param name="preview">True for the review card; false for a direct export, whose PNG is decoded in full and which makes no preview.</param>
    internal Task<ExportPrepared> PrepareAsync( Session snapshot, SceneId sceneId, Viewport viewport, float scale, bool annotated,
        bool antialiasing, InkColors colors, CancellationToken stop, Func<AssetId, ReadOnlyMemory<byte>?>? assets = null,
        CaptureGeometry? output = null, IDesktopCapture? direct = null, bool preview = false )
    {
        return Task.Run( async ( ) =>
        {
            var scene = snapshot.Document.Scenes.Single( item => item.Id == sceneId );
            var backdrop = snapshot.Document.BackdropOf( scene );
            var plan = ExportRasterResolver.Resolve( output ?? default, viewport.Size, scale, [] );

            return await new ExportPreparationService( direct )
                .PrepareAsync( scene, backdrop, viewport, plan, snapshot.Document.Assets, assets ?? (_ => null), annotated, stop,
                    antialiasing, colors: colors.Over( backdrop ), preview: preview )
                .ConfigureAwait( false );
        }, stop );
    }

    internal Task<OperationCompletion<OperationMessage>> DeliverAsync( byte[] png, string sink, CaptureConfig config, CaptureName name,
        CancellationToken stop, bool? drawings = null )
    {
        return DeliverImageAsync( png, png, sink, config, name, SharpMarker.Services.TokenNames.Png, false, stop, drawings );
    }

    internal Task<OperationCompletion<OperationMessage>> DeliverCaptureAsync( byte[] bytes, byte[] png, string sink, CaptureConfig config, CaptureName name,
        CancellationToken stop, bool drawings = false )
    {
        var exit = sink == ConfigTokens.Clipboard || config.ExitAfterCapture;

        return DeliverImageAsync( bytes, png, sink, config, name, config.Format, exit, stop, drawings );
    }

    private async Task<OperationCompletion<OperationMessage>> DeliverImageAsync( byte[] bytes, byte[] png, string sink, CaptureConfig config,
        CaptureName name, string format, bool exit, CancellationToken stop, bool? drawings )
    {
        stop.ThrowIfCancellationRequested( );
        WorkerNotice? fileNotice = null;
        string? savedPath = null;
        var success = true;
        var copies = ShouldCopy( sink, config );
        var copied = false;
        if ( sink != ConfigTokens.Clipboard )
        {
            var saved = await SaveAsync( bytes, config, name, format, stop, drawings )
                .ConfigureAwait( false );
            var file = saved switch
            {
                CaptureFileResult.Published confirmed => (Success: true, Path: ( string? ) confirmed.Path,
                    Notice: ( WorkerNotice ) new CaptureSavedNotice( Path.GetFileName( confirmed.Path ) )),
                CaptureFileResult.PublishedUnconfirmed warning => (Success: false, Path: ( string? ) null, Notice: warning.Warning),
                CaptureFileResult.NotPublished failed => (Success: false, Path: ( string? ) null, Notice: failed.Failure),
                null => throw new InvalidOperationException( )
            };

            success = file.Success;
            savedPath = file.Path;
            fileNotice = file.Notice;
        }

        if ( copies )
        {
            stop.ThrowIfCancellationRequested( );
            try
            {
                await clipboard
                    .WritePngAsync( png, stop )
                    .ConfigureAwait( false );
                copied = true;
            }
            catch ( Exception error ) when ( error is not OutOfMemoryException and not OperationCanceledException )
            {
                // A successful file remains available even when native clipboard publication fails.
                _failures.Report( PreviewFailureNames.ClipboardImage, error );
            }

            success &= copied;
        }

        var feedback = new CaptureDeliveredNotice( fileNotice, copies, copied );
        if ( !success )
        {
            return new OperationFailure( feedback );
        }

        return new OperationMessage( feedback, exit, savedPath );
    }

    private Task<CaptureFileResult> SaveAsync( byte[] bytes, CaptureConfig config, CaptureName name, string format, CancellationToken stop, bool? drawings )
    {
        return Task.Run<CaptureFileResult>( ( ) =>
        {
            try
            {
                var directory = ResolveDirectory( config.ScreenshotDirectory, home ?? UserHome( ) );

                var now = DateTimeOffset.Now;
                var result = new CaptureFileSaver( ).Save( directory, config.FilenameTemplate, name, format, bytes, now, stop,
                    directoryResolved: OperatingSystem.IsWindows( ) );
                if ( drawings is { } included && result is CaptureFileResult.Published saved )
                {
                    RecentCaptures?.Record( new( now.ToUniversalTime( ), saved.Path, included ) );
                }

                return result;
            }
            catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or ArgumentException )
            {
                return new CaptureFileResult.NotPublished( new ScreenshotSaveFailedNotice( error.Message ) );
            }
        }, stop );
    }

    internal async Task CopyRecentScreenshotAsync( string path )
    {
        var history = RecentCaptures;
        if ( history is null )
        {
            throw new FileNotFoundException( null, path );
        }

        var png = await Task.Run( ( ) =>
            ClipboardPng( history.ReadImage( path ), Path.GetExtension( path ).TrimStart( '.' ) ) );
        if ( png is null )
        {
            throw new IOException( "The saved screenshot could not be decoded." );
        }

        await clipboard.WritePngAsync( png, CancellationToken.None );
    }

    internal static string ResolveDirectory( string configured, string home )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            var expanded = ConfigPaths.ExpandText( configured, home );

            return Path.IsPathFullyQualified( expanded ) ? Path.GetFullPath( expanded ) : FallbackDirectory( home );
        }

        if ( IsHomeRelative( configured ) )
        {
            return Path.GetFullPath( Path.Combine( home, configured[PreviewExportNames.HomePrefix.Length..] ) );
        }

        if ( IsMacPath( configured ) )
        {
            return Path.GetFullPath( configured );
        }

        return FallbackDirectory( home );
    }

    private static string FallbackDirectory( string home ) => Path.Combine( home, PreviewExportNames.PicturesDirectory, PreviewExportNames.ExportDirectory );

    private static bool IsHomeRelative( string path ) =>
        path.StartsWith( PreviewExportNames.HomePrefix, StringComparison.Ordinal ) && !path.Contains( '$', StringComparison.Ordinal );

    private static bool IsMacPath( string path ) =>
        Path.IsPathFullyQualified( path ) && !IsLinuxPath( path ) && !path.Contains( '$', StringComparison.Ordinal );

    private static bool IsLinuxPath( string path ) => PreviewExportNames.LinuxRoots.Any( root =>
        path == root || path.StartsWith( root + Path.DirectorySeparatorChar, StringComparison.Ordinal ) );

    private static bool ShouldCopy( string sink, CaptureConfig config ) =>
        sink is ConfigTokens.Clipboard or ConfigTokens.Both || sink == PreviewExportNames.DefaultSink && config.CopyToClipboard;

    internal static string UserHome( ) => Environment.GetFolderPath( Environment.SpecialFolder.UserProfile );

    internal static string Sink( ExportCanvas request )
    {
        if ( !request.Clipboard )
        {
            return PreviewExportNames.DefaultSink;
        }

        return request.AlsoSave ? ConfigTokens.Both : ConfigTokens.Clipboard;
    }

    internal static string Sink( DeliverReview request ) => request.Sink ?? (request.Clipboard ? ConfigTokens.Clipboard : PreviewExportNames.FileSink);

    internal static CaptureName Name( Session snapshot, SceneId sceneId )
    {
        var scene = snapshot.Document.Scenes.Single( item => item.Id == sceneId );

        return new( scene.Name, snapshot.Document.BoardOf( scene ).Name, scene.Name );
    }

    internal static byte[]? ClipboardPng( byte[]? bytes, string format )
    {
        if ( bytes is null || format == ImageFormats.Png )
        {
            return bytes;
        }

        // The native transport uses PNG/TIFF; keep the pixels of the configured JPEG, as Linux clipboard delivery does.
        using var bitmap = SKBitmap.Decode( bytes );
        if ( bitmap is null )
        {
            return null;
        }

        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, EncodingNames.PngQuality );

        return encoded?.ToArray( );
    }

    private static class EncodingNames
    {
        internal const int PngQuality = 100;
    }
}

internal static class PreviewExportNames
{
    internal const string FileSink = "file";

    internal const string DefaultSink = "default";

    internal const string HomePrefix = "~/";

    internal static readonly string[] LinuxRoots = ["/home", "/root", "/run", "/mnt", "/media"];

    internal const string PicturesDirectory = "Pictures";

    /// <summary>The fallback folder under Pictures, named as the Linux build names its own folders.</summary>
    internal const string ExportDirectory = PathNames.Wayscriber;
}
