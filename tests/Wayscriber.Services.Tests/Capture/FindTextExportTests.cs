using System.IO.Compression;
using System.Text;
using Wayscriber.Domain;
using Wayscriber.Services.Capture;
using Wayscriber.TestSupport;

namespace Wayscriber.Services.Tests;

/// <summary>Real export and capture workers receive the controller's snapshot while its search highlights are showing.</summary>
[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class FindTextExportTests
{
    private const int Width = 800;

    private const int Height = 600;

    private static readonly CaptureGeometry Output = new( "TEST", 0, 0, Width, Height, Width, Height );

    [Fact]
    public async Task SearchChromeIsAbsentFromCanvasExportsScreenshotsRegionsAndPdfPages( )
    {
        var s = Scenario.Start( size: new( Width, Height ) );
        s
            .Command( "enter_text_mode" )
            .Press( 200, 200 )
            .Release( )
            .Text( "hello" )
            .Key( TestKeys.Enter );

        var before = await Pictures( s.App );
        s
            .Key( TestKeys.CtrlF )
            .Text( "hello" );

        Assert.Contains( s.App.Build( ), node => node.Payload is FindHighlightVisual { Current: true } );
        var found = await Pictures( s.App );

        Assert.Equal( before.Png, found.Png );
        Assert.Equal( before.Screenshot, found.Screenshot );
        Assert.Equal( before.Region, found.Region );
        Assert.Equal( before.PdfPage, found.PdfPage );
    }

    [Theory]
    [InlineData( "capture_full_screen" )]
    [InlineData( "review_canvas_png" )]
    [InlineData( "review_annotated_screen_png" )]
    public void AcquisitionDisplayNodesExcludeFindHighlights( string command )
    {
        var s = Scenario.Start( size: new( Width, Height ) )
            .Command( "enter_text_mode" )
            .Press( 200, 200 )
            .Release( )
            .Text( "hello" )
            .Key( TestKeys.Enter )
            .Key( TestKeys.CtrlF )
            .Text( "hello" );

        Assert.Contains( s.App.Build( ), node => node.Payload is FindHighlightVisual { Current: true } );
        s.Command( command );
        Assert.Contains( "find-text", s.Surfaces );
        Assert.Contains( s.App.State.Surfaces.Items, surface => surface.Traits.HasFlag( SurfaceTraits.HidePresentation ) );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is FindHighlightVisual );
    }

    private static async Task<(byte[] Png, byte[] Screenshot, byte[] Region, string PdfPage)> Pictures( InteractionController app )
    {
        var session = app.PersistenceSnapshot;
        var scene = session.Document.Active;
        var view = app.State.Viewport;
        var stop = TestContext.Current.CancellationToken;

        var image = await new ExportPreparationService( )
            .PrepareAsync( scene, session.Document.BackdropOf( scene ), view,
                new( Width, Height, 1, null, null ), session.Document.Assets, _ => null, false, stop );

        var prepared = Assert.IsType<ReviewImage>( image.Value );
        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( Width, Height, 255, 255, 255 ), true, null, Output: Output ) );
        var annotated = new AnnotatedDesktopCapture( session, view, Output, _ => null );

        var capture = await new CaptureService( TimeProvider.System, direct: direct, drawings: annotated )
            .CaptureAsync( Output, "full", stop );

        Assert.True( capture.Success );
        var pdf = PdfExportService.Prepare( session, [new( scene.Id, view )], "Find", 1, _ => null, DateTimeOffset.UnixEpoch, stop );
        var bytes = Assert.IsType<byte[]>( pdf.Value );

        var png = prepared.Png.ToArray( );

        return (png, capture.Pixels!.Value.Bgra.ToArray( ), RegionDrawings( session, view, stop ), PageContent( bytes ));
    }

    private static byte[] RegionDrawings( Session session, Viewport view, CancellationToken stop )
    {
        var desktop = FakeDesktopCapture.Solid( Width, Height, 255, 255, 255 );
        var png = CapturePixels.Png( desktop );
        Assert.NotNull( png );
        var asset = new AssetId( new string( 'e', 64 ) );
        ReadOnlyMemory<byte>? Read( AssetId id ) => id == asset ? png : null;

        var frozen = view with { Frozen = new( asset, true ) };
        var image = RegionReviewPreparation.Prepare( desktop, session, frozen, new( 0, 0, Width, Height ), Read, true, stop );
        Assert.NotNull( image.Region?.Drawings );

        return image.Region.Drawings.Png.ToArray( );
    }

    private static string PageContent( byte[] pdf )
    {
        const string stream = "stream\n";
        const string endStream = "\nendstream";
        var encoded = Encoding.Latin1.GetString( pdf );
        var start = encoded.IndexOf( stream, StringComparison.Ordinal ) + stream.Length;
        var end = encoded.IndexOf( endStream, start, StringComparison.Ordinal );
        using var input = new MemoryStream( pdf, start, end - start );
        using var inflated = new ZLibStream( input, CompressionMode.Decompress );
        using var reader = new StreamReader( inflated, Encoding.Latin1 );

        return reader.ReadToEnd( );
    }
}
