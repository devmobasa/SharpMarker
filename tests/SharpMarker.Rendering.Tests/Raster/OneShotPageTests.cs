using CsCheck;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// A page painted once, for a file or a copy, has the pixels of a frame that shows the page alone, and holds no raster besides the one it is
/// painted into.
/// </summary>
[Collection( "Rendering frame budgets" )]
public sealed class OneShotPageTests
{
    private const int Iterations = 40;

    private const string DumpName = "one-shot";

    private const int LargeWidth = 7680;

    private const int LargeHeight = 4320;

    private const double RasterKiB = LargeWidth * ( double ) LargeHeight * 4 / 1024;

    /// <summary>The picture's own pixels, the decode and what the runtime allocates meanwhile stay well below half a raster.</summary>
    private const double MostRasters = 1.5;

    private const string ClearRefs = "/proc/self/clear_refs";

    private const string Status = "/proc/self/status";

    /// <summary>What Linux takes to begin measuring the peak resident memory afresh.</summary>
    private const string ResetPeak = "5";

    private const string PeakResident = "VmHWM:";

    private const string Resident = "VmRSS:";

    private static readonly RenderColorProfile Mapping = new( new( )
    {
        Mappings = [new( ) { From = "#142850", To = "#00FF00" }]
    } );

    /// <summary>What a generated page lies on: a board, a board with paper, a picture on a board, or a frozen or a live desktop.</summary>
    private static readonly (Backdrop Backdrop, bool Frozen)[] Grounds =
    [
        (Backdrop.Of( BoardLook.Solid( new( 250, 250, 245 ) ), new InheritBackground( ) ), false),
        (Backdrop.Of( BoardLook.Solid( new( 250, 250, 245 ) ) with { Paper = new( PaperKind.Dots, 20 ) }, new InheritBackground( ) ), false),
        (Backdrop.Of( BoardLook.Solid( new( 30, 60, 50 ) ), new ImageBackground( RedactedPage.Picture ) { Frame = new( 20, 15, 380, 285 ) } ), false),
        (Backdrop.Live, true),
        (Backdrop.Live, false)
    ];

    private static readonly InkColors[] Colors =
    [
        InkColors.AsDrawn, RedactedPage.Halos, InkColors.Print, InkColors.Custom( Mapping, StrokeHalo.Off ),
        InkColors.Custom( Mapping, StrokeHalo.On, canvas: true, ui: true ), InkColors.Custom( Mapping, StrokeHalo.Off, canvas: false, ui: true )
    ];

    [Theory]
    [InlineData( 1f )]
    [InlineData( 1.25f )]
    [InlineData( 2f )]
    public void APagePaintedOnceHasThePixelsOfAFrameThatShowsIt( float scale )
    {
        var views = Gen.Select( Gen.Float[0.4f, 2.5f], Gen.Int[-60, 60], Gen.Int[-60, 60] );
        var looks = Gen.Select( Gen.Int[0, Grounds.Length - 1], Gen.Int[0, Colors.Length - 1], Gen.Bool );

        Gen
            .Select( RedactedStacks.Pages, views, looks )
            .Sample( ( pieces, view, look ) =>
            {
                var page = RedactedStacks.Content( pieces, changed: false );
                var (backdrop, frozen) = Grounds[look.Item1];
                var viewport = new Viewport( new( RedactedPage.Width, RedactedPage.Height ) )
                {
                    Zoom = view.Item1,
                    Pan = new( view.Item2, view.Item3 ),
                    Frozen = frozen ? new( RedactedPage.Picture, true ) : null
                };

                AssertMatches( page, backdrop, viewport, scale, Colors[look.Item2], look.Item3 );
            }, iter: Iterations, threads: 1 );
    }

    private static void AssertMatches( RedactedContent page, Backdrop backdrop, Viewport viewport, float scale, InkColors colors, bool antialiasing )
    {
        var scene = Scene.Create( "Page" ) with { Shapes = page.Shapes };
        var size = TargetPixelSize.For( viewport.Size, scale );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );

        // A frame may lay pressure ink down from kept images, which round its edges by a level; a picture painted once fills it directly.
        using var composer = new FrameComposer( text, id => page.Asset( id ), new( PressureRasters: 0 ),
            antialiasing: ( ) => antialiasing, colors: ( ) => colors );

        using var expected = new SKBitmap( size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( expected, ComposerTests.Frame( page.Shapes, backdrop: backdrop ), viewport, scale );

        using var ownText = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var actual = DocumentRaster.Bitmap( scene, backdrop, viewport, size.Width, size.Height, id => page.Asset( id ), page.Info, ownText, antialiasing,
            CancellationToken.None, colors, pixelScale: scale );

        FramePixels.AssertSame( expected, actual, $"{backdrop} at {viewport.Zoom}", DumpName );
    }

    /// <summary>
    /// Memory is the only place where a raster too many shows. A page over a picture used to take three: its own, a kept one and the picture's.
    /// </summary>
    [Fact]
    [Trait( "Category", "Performance" )]
    public void AnExportHoldsOnlyTheRasterItPaints( )
    {
        Assert.SkipUnless( OperatingSystem.IsLinux( ), "The peak resident memory is read from /proc." );

        FrameBudget.AssertFits( MeasureExport );
    }

    private static FrameBudgetRound MeasureExport( )
    {
        var page = RedactedPage.Content( RedactionMode.Secure, RedactedMarks.Above, Beneath.Original );
        var scene = Scene.Create( "Page" ) with { Shapes = page.Shapes };
        var viewport = new Viewport( new( RedactedPage.Width, RedactedPage.Width * LargeHeight / ( float ) LargeWidth ) );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        File.WriteAllText( ClearRefs, ResetPeak );
        var before = KiB( Resident );

        using var picture = DocumentRaster.Bitmap( scene, Grounds[2].Backdrop, viewport, LargeWidth, LargeHeight, id => page.Asset( id ), page.Info, text,
            antialiasing: true, CancellationToken.None );

        var rasters = (KiB( PeakResident ) - before) / RasterKiB;

        return new( rasters < MostRasters, $"a {LargeWidth} × {LargeHeight} export held {rasters:F2} rasters at its peak, budget < {MostRasters}" );
    }

    private static double KiB( string field )
    {
        var line = File
            .ReadLines( Status )
            .First( line => line.StartsWith( field, StringComparison.Ordinal ) );

        return double.Parse( line.AsSpan( field.Length ).TrimEnd( "kB" ), System.Globalization.CultureInfo.InvariantCulture );
    }
}
