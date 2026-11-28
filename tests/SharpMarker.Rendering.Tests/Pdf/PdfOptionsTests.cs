using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class PdfOptionsTests
{
    [Theory]
    [InlineData( PdfPageSize.Screen, PdfOrientation.Auto, 1000, 500 )]
    [InlineData( PdfPageSize.Screen, PdfOrientation.Portrait, 500, 1000 )]
    [InlineData( PdfPageSize.A4, PdfOrientation.Auto, 841.89f, 595.276f )]
    [InlineData( PdfPageSize.A4, PdfOrientation.Portrait, 595.276f, 841.89f )]
    [InlineData( PdfPageSize.Letter, PdfOrientation.Landscape, 792, 612 )]
    [InlineData( PdfPageSize.Letter, PdfOrientation.Portrait, 612, 792 )]
    [InlineData( PdfPageSize.Custom, PdfOrientation.Auto, 800, 600 )]
    [InlineData( PdfPageSize.Custom, PdfOrientation.Portrait, 600, 800 )]
    public void PageBoxFollowsThePaperAndOrientation( PdfPageSize paper, PdfOrientation orientation, float width, float height )
    {
        var layout = Layout( Page( ), new( ) { PageSize = paper, Orientation = orientation } );

        Assert.Equal( new Size2( width, height ), layout.Size );
        Assert.Equal( 1, layout.Scale );
    }

    [Theory]
    [InlineData( PdfPageSize.A4, 595.276f, 841.89f, 595.33337f, 842 )]
    [InlineData( PdfPageSize.Custom, 100.1f, 200.1f, 100, 200 )]
    public void TheWrittenPageBoxCanGrowOrShrinkWithinThePdfsEffectGrid( PdfPageSize paper, float width, float height, float writtenWidth, float writtenHeight )
    {
        var pdf = Encoding.Latin1.GetString( Render( new( )
        {
            PageSize = paper,
            Orientation = PdfOrientation.Portrait,
            CustomWidth = width,
            CustomHeight = height
        } ) );

        var box = Regex.Match( pdf, @"/MediaBox \[0 0 ([\d.]+) ([\d.]+)\]", RegexOptions.CultureInvariant );

        Assert.True( box.Success );
        var actualWidth = float.Parse( box.Groups[1].Value, CultureInfo.InvariantCulture );
        var actualHeight = float.Parse( box.Groups[2].Value, CultureInfo.InvariantCulture );

        Assert.Equal( writtenWidth, actualWidth, .001f );
        Assert.Equal( writtenHeight, actualHeight, .001f );
        Assert.InRange( actualWidth, width - 1f / 3, width + 1f / 3 );
        Assert.InRange( actualHeight, height - 1f / 3, height + 1f / 3 );
    }

    [Fact]
    public void FitViewportCentresTheScreenInsideThePaperMarginAndRetainsTheBoardOffset( )
    {
        var page = Page( ) with { View = new( new( 1000, 500 ) ) { Offset = new( 100, -50 ) } };
        var layout = Layout( page, Square( ) with { PageMargin = 50, Fit = PdfFit.FitViewportToPage } );

        Assert.Equal( new Size2( 600, 600 ), layout.Size );
        Assert.Equal( .5f, layout.Scale );
        Assert.Equal( new Rect2( 50, 175, 550, 425 ), layout.Destination );
        Assert.Equal( new Vector2( 100, -50 ), layout.Source.Offset );
        Assert.Equal( new Size2( 1000, 500 ), layout.Source.Size );
    }

    [Fact]
    public void ActualSizeStartsAtTheMarginAndClipsRatherThanShrinks( )
    {
        var layout = Layout( Page( ), Square( ) with { PageMargin = 20 } );

        Assert.Equal( 1, layout.Scale );
        Assert.Equal( new Rect2( 20, 20, 580, 520 ), layout.Destination );
    }

    [Fact]
    public void FitContentUsesPaintedBoundsWithSourcePaddingAndIgnoresTheViewportOffset( )
    {
        var box = ComposerTests.Box( -100, 200 ) with
        {
            Size = new( 40, 30 ),
            Style = ComposerTests.Box( 0, 0 )
                    .Style with
            {
                Width = 2
            }
        };

        var page = Page( ) with
        {
            Scene = Page( )
                    .Scene with
            {
                Shapes = [box]
            }
        };

        var layout = Layout( page, Square( ) with { Fit = PdfFit.FitContentToPage, ContentSourcePadding = 20 } );

        // Box is 40 × 30: a two-unit stroke plus a half-unit antialias fringe on every side.
        Assert.Equal( new Vector2( -121.5f, 178.5f ), layout.Source.Offset );
        Assert.Equal( new Size2( 83, 73 ), layout.Source.Size );
        Assert.Equal( 600f / 83, layout.Scale, .001f );
        Assert.Equal( 0, layout.Destination.Left, .001f );
        Assert.Equal( (600 - 73 * 600f / 83) / 2, layout.Destination.Top, .001f );
    }

    [Fact]
    public void EmptyContentFallsBackToTheViewport( )
    {
        var layout = Layout( Page( ), Square( ) with { Fit = PdfFit.FitContentToPage } );

        Assert.Equal( new Size2( 1000, 500 ), layout.Source.Size );
        Assert.Equal( .6f, layout.Scale );
        Assert.Equal( new Rect2( 0, 150, 600, 450 ), layout.Destination );
    }

    [Fact]
    public void APaperMarginThatConsumesThePageRefusesExport( )
    {
        Assert.Throws<ArgumentException>( ( ) => Render( Square( ) with { CustomWidth = 20, CustomHeight = 20, PageMargin = 10 } ) );
    }

    [Theory]
    [InlineData( 0, 500 )]
    [InlineData( 1000, 0 )]
    public void InvalidViewportSizesAreRefused( float width, float height )
    {
        var page = Page( ) with { View = new( new( width, height ) ) };
        Assert.Throws<ArgumentException>( ( ) => Layout( page, new( ) ) );
    }

    [Theory]
    [InlineData( PdfLabelContent.BoardAndPage, "Ideas - Plan (2/3)" )]
    [InlineData( PdfLabelContent.DocumentPage, "2/3" )]
    [InlineData( PdfLabelContent.BoardName, "Ideas" )]
    [InlineData( PdfLabelContent.PageName, "Plan" )]
    [InlineData( PdfLabelContent.CustomTemplate, "Ideas - Plan (2/3)" )]
    public void LabelContentUsesNamesAndDocumentWideNumbers( PdfLabelContent content, string expected )
    {
        var page = Page( ) with { LabelValues = new Dictionary<string, string> { ["board_name"] = "Ideas", ["page_name"] = "Plan" } };

        Assert.Equal( expected, PdfPageLabels.Text( page, 1, 3, PdfExportOptions.From( new( ) { LabelContent = content } ) ) );
    }

    [Fact]
    public void DefaultsRemainIdenticalAndOnlyLabelsAddFontsToAnEmptyVectorPage( )
    {
        Assert.Equal( Render( null ), Render( new( ) ) );
        Assert.DoesNotContain( "/FontFile", Encoding.Latin1.GetString( Render( new( ) ) ) );
        Assert.Contains( "/FontFile", Encoding.Latin1.GetString( Render( new( ) { Labels = true } ) ) );
    }

    private static PdfConfig Square( ) => new( ) { PageSize = PdfPageSize.Custom, CustomWidth = 600, CustomHeight = 600 };

    [Theory]
    [InlineData( PdfLabelPosition.TopLeft, true, true )]
    [InlineData( PdfLabelPosition.TopRight, false, true )]
    [InlineData( PdfLabelPosition.BottomLeft, true, false )]
    [InlineData( PdfLabelPosition.BottomRight, false, false )]
    [InlineData( PdfLabelPosition.BottomCenter, null, false )]
    public void LabelsPaintAtTheRequestedPaperEdge( PdfLabelPosition position, bool? left, bool top )
    {
        using var bitmap = Label( "X", 300, 200, position );
        var painted = Painted( bitmap );

        Assert.True( painted.Width is > 12 and < 40 );
        Assert.True( painted.Height is > 6 and < 30 );
        Assert.InRange( painted.Top - (top ? 12 : 188 - painted.Height), -1, 1 );
        if ( left is { } atLeft )
        {
            Assert.InRange( painted.Left - (atLeft ? 12 : 288 - painted.Width), -1, 1 );
        }
        else
        {
            Assert.InRange( painted.MidX, 149, 151 );
        }

        Assert.True( bitmap.Pixels.Any( color => color is { Alpha: > 240, Red: < 100 } ), "The label must include shaped dark text" );
    }

    [Theory]
    [InlineData( "A very long page name with e\u0301 and 👩‍💻 repeated to fill the label" )]
    [InlineData( "مرحبا بالعالم هذه تسمية طويلة للصفحة" )]
    public void LongLabelsFitOneLineWithoutPaintingPastTheMargin( string label )
    {
        using var bitmap = Label( label, 100, 100, PdfLabelPosition.TopLeft );
        var painted = Painted( bitmap );

        Assert.True( painted.Width > 12 );
        Assert.True( painted.Height < 30 );
        Assert.True( painted is { Left: >= 12, Right: <= 88 } );
    }

    [Theory]
    [InlineData( "", 100, 100, true )]
    [InlineData( "   ", 100, 100, true )]
    [InlineData( "Label", 20, 20, true )]
    [InlineData( "Label", 100, 10, true )]
    [InlineData( "Label", 100, 100, false )]
    public void EmptyDisabledOrUnplaceableLabelsAreOmitted( string label, int width, int height, bool enabled )
    {
        using var bitmap = Label( label, width, height, PdfLabelPosition.TopLeft, enabled );

        Assert.All( bitmap.Pixels, color => Assert.Equal( 0, color.Alpha ) );
    }

    [Theory]
    [InlineData( "Header\u2028Footer", true )]
    [InlineData( "Header\u2029Footer", true )]
    [InlineData( "Header\u2028Footer", false )]
    [InlineData( "Header\u2029Footer", false )]
    public void ParagraphSeparatorsDoNotMakeLabelsTallerOrHideThem( string label, bool template )
    {
        using var pixels = Label( label, 300, 50, PdfLabelPosition.TopLeft, literal: template );
        var painted = Painted( pixels );

        Assert.True( painted is { Width: > 12, Height: > 6 }, "The label must remain visible" );
        Assert.True( painted.Height < 25, "The label must fit on one line" );
    }

    private static SKBitmap Label( string label, int width, int height, PdfLabelPosition position, bool enabled = true, bool literal = false )
    {
        var bitmap = new SKBitmap( width, height );
        bitmap.Erase( SKColors.Transparent );
        using var canvas = new SKCanvas( bitmap );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var page = Page( ) with
        {
            Scene = Page( )
                    .Scene with
            {
                Name = label
            }
        };

        PdfPageLabels.Paint( canvas, text, page, 0, 1, new( width, height ),
            PdfExportOptions.From( new( )
            {
                Labels = enabled,
                LabelContent = literal ? PdfLabelContent.CustomTemplate : PdfLabelContent.PageName,
                LabelTemplate = literal ? label : PdfLabelTemplate.Default,
                LabelPosition = position
            } ) );

        return bitmap;
    }

    private static SKRectI Painted( SKBitmap bitmap )
    {
        var left = bitmap.Width;
        var top = bitmap.Height;
        var right = 0;
        var bottom = 0;
        for ( var y = 0; y < bitmap.Height; y++ )
        {
            for ( var x = 0; x < bitmap.Width; x++ )
            {
                if ( bitmap.GetPixel( x, y )
                         .Alpha ==
                     0 )
                {
                    continue;
                }

                left = Math.Min( left, x );
                top = Math.Min( top, y );
                right = Math.Max( right, x + 1 );
                bottom = Math.Max( bottom, y + 1 );
            }
        }

        return new( left, top, right, bottom );
    }

    private static PdfPage Page( )
    {
        var scene = Scene.Create( "Plan", new TransparentBackground( ) );

        return new( scene, Backdrop.Of( BoardLook.Transparent, scene.Background ), new( new( 1000, 500 ) ) );
    }

    private static PdfPageLayout Layout( PdfPage page, PdfConfig options )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );

        return PdfPageLayout.Resolve( page, painter, PdfExportOptions.From( options ) );
    }

    private static byte[] Render( PdfConfig? options ) => DocumentPdf.Render( [Page( )], "Test", 1, _ => null, _ => null, DateTimeOffset.UnixEpoch,
        ComposerTests.Font( ), TestContext.Current.CancellationToken, options: options is null ? null : PdfExportOptions.From( options ) );
}
