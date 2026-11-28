using System.Globalization;
using System.Text;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Foundation;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;

namespace SharpMarker.Services.Capture;

/// <summary>Writes a whole board privately, then publishes its completed folder without replacing any earlier export.</summary>
public sealed class MarkdownExportService( FileOperations? files = null )
{
    public const string DocumentName = "board.md";

    /// <summary>How the name of an export's private staging folder begins, beside the folder it becomes.</summary>
    internal const string TemporaryPrefix = ".markdown.tmp-";

    private const string PagePrefix = "page-";

    private const string PictureExtension = ".png";

    private const string PageNumberFormat = "D2";

    private const string PageHeading = "## ";

    private const string BoardHeading = "# ";

    private const string ParagraphBreak = "\n\n";

    private const char LineFeed = '\n';

    private const string PageNameSeparator = ": ";

    private const string ImageAltPrefix = "![";

    private const string ImageLinkPrefix = "](./";

    private const string AltTextEscapes = "\\[]*_`<>&~";

    private const string ImageLinkSuffix = ")";

    private const string CollisionSeparator = "_";

    private const int MostNumberedNames = 999;

    private readonly FileOperations _files = files ?? FileOperations.Durable;

    public CaptureFileResult Save( SaveBoardMarkdown request, CaptureConfig capture, PdfConfig pdf, float scale,
        Func<AssetId, ReadOnlyMemory<byte>?> assets, DateTimeOffset now, CancellationToken stop, InkColors? colors = null,
        Action<int, int>? progress = null )
    {
        string? temporary = null;
        string? published = null;
        CaptureFileResult? result;
        WorkerNotice? cleanupFailure = null;
        System.Runtime.ExceptionServices.ExceptionDispatchInfo? canceled = null;
        try
        {
            result = SaveFolder( );
        }
        catch ( OperationCanceledException error )
        {
            canceled = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture( error );
            result = null;
        }
        catch ( PublicationCleanupException error )
        {
            var detail = error.Folder + ": " + error.CleanupFailure.Message;
            result = new CaptureFileResult.NotPublished( new MarkdownExportNotice( MarkdownExportTextKey.CleanupFailed, detail ) );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException )
        {
            result = Failed( published, error );
        }

        finally
        {
            cleanupFailure = RemoveStaging( temporary );
        }

        if ( cleanupFailure is not null )
        {
            return new CaptureFileResult.NotPublished( cleanupFailure );
        }

        canceled?.Throw( );

        if ( result is null )
        {
            throw new InvalidOperationException( );
        }

        return result;

        CaptureFileResult SaveFolder( )
        {
            stop.ThrowIfCancellationRequested( );
            var prepared = PdfExportService.PreparePages( request.Snapshot, request.Pages, assets, stop, pdf );
            if ( !prepared.TryGetOk( out var pages, out var failure ) )
            {
                return new CaptureFileResult.NotPublished( failure );
            }

            var directory = CaptureFileSaver.PrepareDirectory( capture.ScreenshotDirectory );
            CaptureTemporaries.Collect( directory, now, _files );
            var unique = Guid
                .NewGuid( )
                .ToString( global::SharpMarker.Config.GuidFormats.Compact );

            temporary = Path.Combine( directory, TemporaryPrefix + unique );
            _files.CreatePrivateDirectory( temporary );
            WriteBoard( temporary, request, pages, pdf, scale, assets, stop, colors, progress );
            _files.FlushDirectory( temporary );
            var name = new CaptureName( request.Name, request.Name, ExportNames.AllPages );
            var folder = CaptureFilename.Format( capture.PdfFilenameTemplate, name, now );
            published = Publish( temporary, directory, folder, stop );
            if ( published is null )
            {
                return new CaptureFileResult.NotPublished( new MarkdownExportNotice( MarkdownExportTextKey.NamesExhausted, "" ) );
            }

            temporary = null;
            _files.FlushDirectory( directory );

            return new CaptureFileResult.Published( Path.Combine( published, DocumentName ) );
        }
    }

    /// <summary>
    /// A failure before publication saved nothing. One after it, the flush of the screenshot folder, leaves the folder published: its
    /// document is returned with the warning, as a screenshot's file is.
    /// </summary>
    private static CaptureFileResult Failed( string? published, Exception error )
    {
        if ( published is null )
        {
            return new CaptureFileResult.NotPublished( new MarkdownExportNotice( MarkdownExportTextKey.Failed, error.Message ) );
        }

        return new CaptureFileResult.PublishedUnconfirmed( Path.Combine( published, DocumentName ),
            new MarkdownExportNotice( MarkdownExportTextKey.DurabilityUnconfirmed, error.Message ) );
    }

    private WorkerNotice? RemoveStaging( string? temporary )
    {
        if ( temporary is null || !Directory.Exists( temporary ) )
        {
            return null;
        }

        try
        {
            // Only our private staging folder is removed. Earlier exports are never touched by another attempt.
            foreach ( var file in Directory.GetFiles( temporary ) )
            {
                _files.Delete( file );
            }

            _files.DeleteDirectory( temporary );

            return null;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return new MarkdownExportNotice( MarkdownExportTextKey.CleanupFailed, temporary + ": " + error.Message );
        }
    }

    private void WriteBoard( string folder, SaveBoardMarkdown request, IReadOnlyList<PdfPage> pages, PdfConfig options, float scale,
        Func<AssetId, ReadOnlyMemory<byte>?> assets, CancellationToken stop, InkColors? colors, Action<int, int>? progress )
    {
        var markdown = new StringBuilder( BoardHeading + MarkdownHeading.Escape( request.Name ) + ParagraphBreak );
        var metadata = request.Snapshot.Document.Assets;
        for ( var index = 0; index < pages.Count; index++ )
        {
            stop.ThrowIfCancellationRequested( );
            var page = pages[index];
            var filename = PagePrefix + (index + 1).ToString( PageNumberFormat, CultureInfo.InvariantCulture ) + PictureExtension;
            var png = DocumentPdf.Picture( page, scale, assets, id => metadata.GetValueOrDefault( id ), stop, colors,
                PdfExportOptions.From( options ), index, pages.Count );

            _files.WriteNewFile( Path.Combine( folder, filename ), stream => stream.Write( png ) );
            var label = PageLabel( page.Scene, index, request.PageLabelFormat );
            AppendPage( markdown, label, filename, request.PageText[index] );
            progress?.Invoke( index + 1, pages.Count );
        }

        stop.ThrowIfCancellationRequested( );

        // Page separators stay between pages; the file itself has exactly one final line feed, even after an empty page.
        var content = markdown.ToString( );
        content = content.TrimEnd( LineFeed ) + LineFeed;
        var bytes = Encoding.UTF8.GetBytes( content );
        _files.WriteNewFile( Path.Combine( folder, DocumentName ), stream => stream.Write( bytes ) );
    }

    private static string PageLabel( Scene page, int index, string format )
    {
        var label = string.Format( CultureInfo.InvariantCulture, format, index + 1 );
        if ( !string.IsNullOrWhiteSpace( page.Name ) )
        {
            label += PageNameSeparator + page.Name;
        }

        return label;
    }

    private static void AppendPage( StringBuilder markdown, string label, string filename, string text )
    {
        markdown
            .Append( PageHeading )
            .Append( MarkdownHeading.Escape( label ) )
            .Append( ParagraphBreak )
            .Append( ImageAltPrefix )
            .Append( EscapeAltText( label ) )
            .Append( ImageLinkPrefix )
            .Append( Uri.EscapeDataString( filename ) )
            .Append( ImageLinkSuffix )
            .Append( ParagraphBreak );

        markdown.Append( text );
        if ( text.Length > 0 )
        {
            markdown.Append( LineFeed );
        }
    }

    private static string EscapeAltText( string label )
    {
        var escaped = new StringBuilder( label.Length );
        foreach ( var character in label )
        {
            if ( AltTextEscapes.Contains( character ) )
            {
                escaped.Append( '\\' );
            }

            escaped.Append( character );
        }

        return escaped.ToString( );
    }

    private static string? Publish( string temporary, string directory, string name, CancellationToken stop )
    {
        for ( var collision = 0; collision <= MostNumberedNames; collision++ )
        {
            stop.ThrowIfCancellationRequested( );
            var suffix = collision == 0 ? "" : CollisionSeparator + collision.ToString( CultureInfo.InvariantCulture );
            var path = Path.Combine( directory, name + suffix );
            if ( NativeFiles.TryMoveDirectoryNoReplace( temporary, path ) )
            {
                return path;
            }
        }

        return null;
    }
}
