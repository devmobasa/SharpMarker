using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Processes;

namespace SharpMarker.Services.Images;

/// <summary>A PDF's pages rendered and admitted as images, how many more it has, or why it could not be read.</summary>
public sealed record PdfImportResult( IReadOnlyList<ImageAdmission> Pages, int LeftOut, WorkerNotice? Failure );

/// <summary>
/// Renders a PDF through Poppler on a worker, a page at a time, in a private temporary folder that goes on every path. A PDF is hostile input: nothing
/// runs through a shell, the path is absolute so a name cannot read as an option, a page has a time limit, and output is read back only by the name asked
/// for and through the same limits as an imported image. Poppler is optional, and a machine without it gets a notice saying so.
/// </summary>
public sealed class PdfImportService( IProcessRunner runner, string information = PdfImportService.Information, string renderer = PdfImportService.Renderer )
{
    internal const string Information = "pdfinfo";

    internal const string Renderer = "pdftoppm";

    private const int LongestPagePixels = 2400;

    private const float PointsPerInch = 72;

    private const int MostPageBytes = 32 * 1024 * 1024;

    /// <summary>More pages than a document may hold: pdfinfo stops at the last page.</summary>
    private const string MostPagesAsked = "100000";

    private const string PageFile = "page";

    private const string PasswordWord = "password";

    private const string PageWord = "Page";

    private const string SizeWord = "size:";

    private static readonly TimeSpan PageDeadline = TimeSpan.FromSeconds( 60 );

    /// <param name="mostBytes">The room the session has for images: rendering stops there, as more pages could only be left out afterwards.</param>
    public async Task<PdfImportResult> ImportAsync( string path, int dpi, int mostPages, long mostBytes, Action<int, int>? progress, CancellationToken stop )
    {
        var file = Path.GetFullPath( path );
        var info = await runner
            .RunAsync( information, ["-f", "1", "-l", MostPagesAsked, file], new( PageDeadline, Lifetime: ChildLifetime.Owned ), cancellationToken: stop )
            .ConfigureAwait( false );

        if ( InfoFailure( info ) is { } refused )
        {
            return new( [], 0, refused );
        }

        var sizes = PageSizes( info.Text );
        if ( sizes.Count == 0 )
        {
            return new( [], 0, new FixedWorkerNotice( WorkerNoticeId.PdfDamaged ) );
        }

        var kept = Math.Min( sizes.Count, mostPages );
        var folder = Directory.CreateTempSubdirectory( "wayscriber-pdf-" );
        try
        {
            var pages = await RenderPages( file, folder.FullName, sizes, kept, dpi, mostBytes, progress, stop )
                .ConfigureAwait( false );

            return pages.Failure is null ? pages with { LeftOut = sizes.Count - pages.Pages.Count } : pages;
        }
        finally
        {
            folder.Delete( recursive: true );
        }
    }

    private async Task<PdfImportResult> RenderPages( string file, string folder, List<float> sizes, int count, int dpi, long mostBytes,
        Action<int, int>? progress, CancellationToken stop )
    {
        var pages = new List<ImageAdmission>( count );
        var bytes = 0L;
        var prefix = Path.Combine( folder, PageFile );
        for ( var number = 1; number <= count; number++ )
        {
            stop.ThrowIfCancellationRequested( );
            var result = await runner
                .RunAsync( renderer, RenderArguments( file, prefix, number, sizes[number - 1], dpi ),
                    new( PageDeadline, Lifetime: ChildLifetime.Owned ), cancellationToken: stop )
                .ConfigureAwait( false );

            if ( !result.Success )
            {
                return new( [], 0, Failure( result ) );
            }

            var image = ImageFileImportService.Read( prefix + ".png", stop );
            if ( image.Asset is null )
            {
                return new( [], 0, image.Failure ?? new FixedWorkerNotice( WorkerNoticeId.PdfDamaged ) );
            }

            bytes += image.Asset.Bytes;
            if ( bytes > mostBytes )
            {
                break;
            }

            pages.Add( image );
            progress?.Invoke( number, count );
        }

        return new( pages, 0, null );
    }

    /// <summary>One page at the wanted density, scaled down to the longest side an image page should have.</summary>
    internal static IReadOnlyList<string> RenderArguments( string file, string prefix, int number, float longestPoints, int dpi )
    {
        var page = number.ToString( CultureInfo.InvariantCulture );
        var density = dpi.ToString( CultureInfo.InvariantCulture );
        List<string> arguments = ["-png", "-singlefile", "-f", page, "-l", page, "-r", density];
        if ( longestPoints / PointsPerInch * dpi > LongestPagePixels )
        {
            arguments.AddRange( ["-scale-to", LongestPagePixels.ToString( CultureInfo.InvariantCulture )] );
        }

        arguments.AddRange( [file, prefix] );

        return arguments;
    }

    /// <summary>The longest side of each page in points, from pdfinfo's "Page    1 size: 612 x 792 pts" lines.</summary>
    internal static List<float> PageSizes( string information )
    {
        var sizes = new List<float>( );
        foreach ( var line in information.Split( '\n' ) )
        {
            var words = line.Split( ' ', StringSplitOptions.RemoveEmptyEntries );
            if ( words.Length >= 6 && words[0] == PageWord && words[2] == SizeWord && Number( words[3] ) is { } width && Number( words[5] ) is { } height )
            {
                sizes.Add( MathF.Max( width, height ) );
            }
        }

        return sizes;
    }

    private static float? Number( string word ) => float.TryParse( word, NumberStyles.Float, CultureInfo.InvariantCulture, out var value ) ? value : null;

    private static WorkerNotice? InfoFailure( ProcessResult result ) => result.Success ? null : Failure( result );

    private static WorkerNotice Failure( ProcessResult result )
    {
        if ( result.Failure == ProcessFailure.Start )
        {
            return new FixedWorkerNotice( WorkerNoticeId.PopplerMissing );
        }

        if ( result.Error.Contains( PasswordWord, StringComparison.OrdinalIgnoreCase ) )
        {
            return new FixedWorkerNotice( WorkerNoticeId.PdfPasswordProtected );
        }

        return new FixedWorkerNotice( WorkerNoticeId.PdfDamaged );
    }
}
