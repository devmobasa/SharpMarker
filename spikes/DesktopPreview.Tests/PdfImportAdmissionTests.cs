using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class PdfImportAdmissionTests
{
    [Theory]
    [InlineData( 2, long.MaxValue, 2, 1 )]
    [InlineData( 3, 0, 0, 3 )]
    [InlineData( 0, long.MaxValue, 0, 3 )]
    public void LimitsStopRenderingAndCountEveryOmittedPage( int mostPages, long mostBytes, int kept, int omitted )
    {
        using var document = new PdfDocumentFake( );
        var progress = new List<(int, int)>( );
        var importer = new PreviewPdfImporter( _ => document );

        using var result = importer.Import( "Chosen.pdf", 72, mostPages, mostBytes, ( done, total ) => progress.Add( (done, total) ), CancellationToken.None );

        Assert.True( result.TryGetValue( out var imported ), result.Describe( UiText.English ) );
        Assert.Equal( "Chosen", imported.Name );
        Assert.Equal( kept, imported.Pages.Length );
        Assert.Equal( omitted, imported.LeftOut );
        Assert.Equal( kept, progress.Count );
        Assert.True( document.Disposed );
        Assert.True( document.Rendered <= Math.Min( mostPages, 3 ) );
    }

    [Fact]
    public void AggregateBudgetIncludesEachPageAndAcceptsTheExactBoundary( )
    {
        using var document = new PdfDocumentFake( );
        var importer = new PreviewPdfImporter( _ => document );

        using var result = importer.Import( "Chosen.pdf", 72, 3, document.Png.Length * 2, null, CancellationToken.None );

        Assert.True( result.TryGetValue( out var imported ) );
        Assert.Equal( 2, imported.Pages.Length );
        Assert.Equal( 1, imported.LeftOut );
        Assert.All( imported.Pages, page => Assert.Equal( document.Png, page.Png.ToArray( ) ) );
    }

    [Theory]
    [InlineData( true, false, "This PDF is password protected" )]
    [InlineData( false, true, "This PDF could not be read" )]
    public void LockedOrDamagedLaterPageReturnsNoPartialBoard( bool locked, bool damaged, string message )
    {
        using var document = new PdfDocumentFake { IsUnlocked = !locked, DamageSecond = damaged };
        var importer = new PreviewPdfImporter( _ => document );

        using var result = importer.Import( "Chosen.pdf", 72, 3, long.MaxValue, null, CancellationToken.None );

        Assert.False( result.TryGetValue( out _ ) );
        Assert.Equal( message, result.Describe( UiText.English ) );
        Assert.True( document.Disposed );
    }

    [Fact]
    public void CancellationBetweenPagesReleasesTheDocumentAndDropsPartialResults( )
    {
        using var document = new PdfDocumentFake( );
        using var cancellation = new CancellationTokenSource( );
        var importer = new PreviewPdfImporter( _ => document );

        Assert.Throws<OperationCanceledException>( ( ) => importer.Import( "Chosen.pdf", 72, 3, long.MaxValue,
            ( _, _ ) => cancellation.Cancel( ), cancellation.Token ) );

        Assert.Equal( 1, document.Rendered );
        Assert.True( document.Disposed );
    }

    [Fact]
    public void InvalidRenderedPngUsesTheSharedAdmissionFailure( )
    {
        using var document = new PdfDocumentFake { CorruptSecondPng = true };
        var importer = new PreviewPdfImporter( _ => document );

        using var result = importer.Import( "Chosen.pdf", 72, 3, long.MaxValue, null, CancellationToken.None );

        Assert.False( result.TryGetValue( out _ ) );
        Assert.Equal( WorkerNoticeId.PngIncomplete, Assert.IsType<FixedWorkerNotice>( result.Failure!.Feedback ).Kind );
    }
}
