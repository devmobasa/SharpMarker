using SharpMarker.Services.Images;
using SharpMarker.Services.Processes;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

/// <summary>A PDF becomes admitted images a page at a time through Poppler, with clear refusals, limits and nothing left behind.</summary>
public sealed class PdfImportServiceTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory( "wayscriber-pdf-test" ).FullName;

    public void Dispose( ) => Directory.Delete( _folder, recursive: true );

    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    private string Pdf( int pages )
    {
        var path = Path.Combine( _folder, "-leading dash.pdf" );
        using var stream = File.Create( path );
        using var document = SKDocument.CreatePdf( stream );
        using var paint = new SKPaint { Color = SKColors.Crimson };
        for ( var page = 0; page < pages; page++ )
        {
            var canvas = document.BeginPage( 612, 792 );
            canvas.DrawRect( 100 + page * 20, 100, 200, 200, paint );
            document.EndPage( );
        }

        document.Close( );

        return path;
    }

    private static async Task SkipWithoutPoppler( )
    {
        var result = await new ProcessRunner( ).RunAsync( PdfImportService.Renderer, ["-v"], new( TimeSpan.FromSeconds( 10 ) ) );
        if ( result.Failure == ProcessFailure.Start )
        {
            Assert.Skip( "Poppler is not installed." );
        }
    }

    private static int TemporaryFolders( ) => Directory
        .GetDirectories( Path.GetTempPath( ), "wayscriber-pdf-*" )
        .Count( path => !path.Contains( "-test", StringComparison.Ordinal ) );

    [Theory]
    [InlineData( 612, 72, false )]
    [InlineData( 1224, 150, true )]
    public void ALargePageIsScaledToTheLongestSide( float points, int dpi, bool scaled )
    {
        var arguments = PdfImportService.RenderArguments( "/tmp/a.pdf", "/tmp/page", 3, points, dpi );

        Assert.Equal( scaled, arguments.Contains( "-scale-to" ) );
        Assert.Equal( ["-png", "-singlefile", "-f", "3", "-l", "3", "-r"], arguments.Take( 7 ) );
        Assert.Equal( "/tmp/page", arguments[^1] );
    }

    [Fact]
    public void PageSizesAreReadFromEachPagesLine( )
    {
        const string Info = "Title: x\nPages:           2\nPage    1 size:      612 x 792 pts (letter)\nPage    2 size:      842.5 x 595 pts (A4)\n";

        Assert.Equal( [792f, 842.5f], PdfImportService.PageSizes( Info ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task EveryPageComesBackAsAnAdmittedImageWithProgressAndNothingLeftBehind( )
    {
        await SkipWithoutPoppler( );
        var steps = new List<int>( );
        var before = TemporaryFolders( );

        var result = await new PdfImportService( new ProcessRunner( ) ).ImportAsync( Pdf( 3 ), 72, 100, long.MaxValue, ( done, _ ) => steps.Add( done ), Stop );

        Assert.Null( result.Failure?.Format( UiText.English ) );
        Assert.Equal( 3, result.Pages.Count );
        Assert.Equal( 612, result.Pages[0].Asset!.Width );
        Assert.Equal( 792, result.Pages[0].Asset!.Height );
        Assert.Equal( [1, 2, 3], steps );
        Assert.Equal( before, TemporaryFolders( ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task PagesPastTheRoomAreCounted( )
    {
        await SkipWithoutPoppler( );

        var result = await new PdfImportService( new ProcessRunner( ) ).ImportAsync( Pdf( 3 ), 72, 2, long.MaxValue, null, Stop );

        Assert.Equal( 2, result.Pages.Count );
        Assert.Equal( 1, result.LeftOut );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task RenderingStopsAtTheRoomForImagesAndCountsTheRest( )
    {
        await SkipWithoutPoppler( );
        var first = await new PdfImportService( new ProcessRunner( ) ).ImportAsync( Pdf( 1 ), 72, 100, long.MaxValue, null, Stop );
        var room = first.Pages[0].Asset!.Bytes * 3 / 2;

        var result = await new PdfImportService( new ProcessRunner( ) ).ImportAsync( Pdf( 3 ), 72, 100, room, null, Stop );

        Assert.Single( result.Pages );
        Assert.Equal( 2, result.LeftOut );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ADamagedFileIsRefusedPlainly( )
    {
        await SkipWithoutPoppler( );
        var path = Path.Combine( _folder, "broken.pdf" );
        await File.WriteAllTextAsync( path, "not a pdf", Stop );

        var result = await new PdfImportService( new ProcessRunner( ) ).ImportAsync( path, 72, 100, long.MaxValue, null, Stop );

        Assert.Empty( result.Pages );
        Assert.Equal( "This PDF could not be read", result.Failure?.Format( UiText.English ) );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task AMissingPopplerSaysSo( )
    {
        var service = new PdfImportService( new ProcessRunner( ), "wayscriber-no-such-program" );
        var result = await service.ImportAsync( "/tmp/a.pdf", 72, 100, long.MaxValue, null, Stop );

        Assert.Equal( "Install Poppler, for pdftoppm and pdfinfo, to import a PDF", result.Failure?.Format( UiText.English ) );
    }
}
