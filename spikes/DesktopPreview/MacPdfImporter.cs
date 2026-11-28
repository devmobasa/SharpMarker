using System.Collections.Immutable;
using SharpMarker.Interaction;
using SharpMarker.Services.Images;

namespace SharpMarker.DesktopPreview;

internal interface IPreviewPdfDocument : IDisposable
{
    bool IsUnlocked { get; }

    int PageCount { get; }

    byte[] RenderPage( int number, int dpi, CancellationToken stop );
}

/// <summary>Admits ordered page images under the engine's budgets; no native object crosses the worker boundary.</summary>
internal sealed class MacPdfImporter( Func<string, IPreviewPdfDocument>? open = null )
{
    private readonly Func<string, IPreviewPdfDocument> _open = open ?? MacPdfDocument.Open;

    internal OperationCompletion<ImportedPdf> Import( string path, int dpi, int mostPages, long mostBytes,
        Action<int, int>? progress, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );

        try
        {
            using var document = _open( Path.GetFullPath( path ) );
            if ( !document.IsUnlocked )
            {
                return OperationCompletion<ImportedPdf>.Failed( WorkerNoticeId.PdfPasswordProtected );
            }

            var count = document.PageCount;
            if ( count <= 0 )
            {
                return OperationCompletion<ImportedPdf>.Failed( WorkerNoticeId.PdfDamaged );
            }

            return RenderPages( document, Path.GetFileNameWithoutExtension( path ), count, dpi, mostPages, mostBytes, progress, stop );
        }
        catch ( Exception error ) when ( error is InvalidDataException or IOException or UnauthorizedAccessException or OverflowException or ArgumentException )
        {
            return OperationCompletion<ImportedPdf>.Failed( WorkerNoticeId.PdfDamaged );
        }
    }

    private static OperationCompletion<ImportedPdf> RenderPages( IPreviewPdfDocument document, string name, int count, int dpi,
        int mostPages, long mostBytes, Action<int, int>? progress, CancellationToken stop )
    {
        var pages = ImmutableArray.CreateBuilder<ImportedImage>( );
        var bytes = 0L;
        var kept = Math.Min( count, mostPages );
        for ( var number = 1; number <= kept; number++ )
        {
            stop.ThrowIfCancellationRequested( );
            var encoded = document.RenderPage( number, dpi, stop );
            var image = ImageImporter.Admit( encoded, stop );
            if ( image is not { Asset: { } asset, Png: { } png } )
            {
                return OperationCompletion<ImportedPdf>.Failed( image.Failure ?? new FixedWorkerNotice( WorkerNoticeId.PdfDamaged ) );
            }

            if ( asset.Bytes > mostBytes - bytes )
            {
                break;
            }

            bytes += asset.Bytes;
            pages.Add( new( asset, png, name ) );
            progress?.Invoke( number, kept );
        }

        stop.ThrowIfCancellationRequested( );

        return new ImportedPdf( name, pages.ToImmutable( ), count - pages.Count );
    }
}
