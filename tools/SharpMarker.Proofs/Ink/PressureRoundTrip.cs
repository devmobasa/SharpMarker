using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Rendering;
using SharpMarker.Services.Persistence;
using SharpMarker.Tooling;
using SkiaSharp;

namespace SharpMarker.Proofs.Ink;

/// <summary>Offline drawing, persistence and export proof. Poppler independently rasterizes the vector PDF at one pixel per point.</summary>
internal static class PressureRoundTrip
{
    internal static readonly Proof Proof = new( "ink", "pressure-roundtrip",
        "Draw pressure ink, save/load, undo/redo and replay; compare PNG and PDF widths. Requires pdftoppm (Poppler).",
        [], [], [], Run );

    private const int CanvasWidth = 400;

    private const int CanvasHeight = 400;

    private const float PenWidth = 40;

    private const float StrokeY = 200;

    private const int ThinColumn = 120;

    private const int ThickColumn = 280;

    private const int ThinWidth = 10;

    private const int ThickWidth = 40;

    private const int WidthTolerancePixels = 1;

    private const byte DarkThreshold = 128;

    private const int ReplayStepMs = 600;

    private const int LongStrokePoints = 20_000;

    private const string FontFixture = "tests/SharpMarker.TestSupport/Fixtures/ExportBaseline/LiberationSans-Regular.ttf";

    private const string PdfName = "pressure.pdf";

    private const string PdfRaster = "pressure-pdf";

    private const string PdfToPpm = "pdftoppm";

    private const string SessionName = "pressure.session.json";

    private const string AssetDirectory = "pressure.assets";

    private static readonly Backdrop White = new( new Rgba( 255, 255, 255 ), null );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        var font = await File.ReadAllBytesAsync( Path.Combine( options.Root, FontFixture ), cancellation )
            .ConfigureAwait( false );

        var facts = CheckInk( options, font, cancellation );
        facts["pdf"] = await RasterPdf( options, cancellation )
            .ConfigureAwait( false );

        return facts;
    }

    /// <summary>Every model and native rendering context is created, used and disposed on this one thread.</summary>
    private static JsonObject CheckInk( ProofOptions options, byte[] font, CancellationToken cancellation )
    {
        using var text = new SkiaTextLayoutEngine( font );
        var clock = new ProofClock( );
        var app = Controller( text, clock );
        Draw( app, [new( 100, 0 ), new( 140, 0 ), new( 260, 1 ), new( 300, 1 )] );
        var facts = new JsonObject { ["owned_compositor"] = false, ["physical_desktop"] = false };
        facts["drawn"] = Raster( options, "drawn", app.State.Scene, font );

        var bytes = SessionCodec.Encode( app.State.Session, 1, AssetDirectory, DateTimeOffset.UnixEpoch );
        File.WriteAllBytes( Path.Combine( options.Output, SessionName ), bytes );
        var decoded = SessionCodec.Decode( bytes );
        Proof.Require( decoded.Success, "The pressure session did not decode." );
        var restored = Controller( text, clock, decoded.Value!.Session );
        facts["loaded"] = Raster( options, "loaded", restored.State.Scene, font );
        restored.Execute( CommandNames.Undo );
        Proof.Require( restored.State.Scene.Shapes.IsEmpty, "Undo did not remove the pressure stroke." );
        restored.Execute( CommandNames.Redo );
        facts["redone"] = Raster( options, "redone", restored.State.Scene, font );
        restored.Execute( CommandNames.ReplayDrawing );
        Proof.Require( restored.State.ShownScene.Shapes.IsEmpty, "Replay did not start before the pressure stroke." );
        clock.Advance( ReplayStepMs );
        restored.Handle( new Tick( clock.GetTimestamp( ) ) );
        facts["replayed"] = Raster( options, "replayed", restored.State.ShownScene, font );

        WritePdf( options, restored.State.Scene, font, cancellation );
        facts["negative_control"] = NegativeControl( options, restored.State.Scene, font );
        facts["long_stroke"] = MeasureStorage( text, clock );

        return facts;
    }

    private static InteractionController Controller( SkiaTextLayoutEngine text, ProofClock clock, Session? session = null ) => new(
        new AppConfig { Drawing = new( ) { DefaultThickness = PenWidth, DefaultColor = "black", SmoothingPasses = 0 } },
        clock, text, new( CanvasWidth, CanvasHeight ), session );

    /// <summary>Each sample is an x coordinate and normalized hardware pressure.</summary>
    private static void Draw( InteractionController app, IReadOnlyList<Point2> samples )
    {
        var first = samples[0];
        app.Handle( new PointerButton( 0, new( first.X, StrokeY ), MouseButton.Left, true, Modifiers.None ) { Pressure = first.Y } );
        foreach ( var sample in samples.Skip( 1 ) )
        {
            app.Handle( new PointerMoved( 0, new( sample.X, StrokeY ), PointerButtons.Left, Modifiers.None ) { Pressure = sample.Y } );
        }

        app.Handle( new PointerButton( 0, new( samples[^1].X, StrokeY ), MouseButton.Left, false, Modifiers.None ) );
    }

    private static JsonObject Raster( ProofOptions options, string name, Scene scene, byte[] font )
    {
        var path = Path.Combine( options.Output, name + StorageNames.Png );
        File.WriteAllBytes( path, RasterBytes( scene, font ) );
        using var image = Png.Load( path );
        var widths = Widths( image );
        Proof.Require( ExpectedWidths( widths ), name + " lost the taper: " + widths );

        return WidthFacts( widths );
    }

    private static byte[] RasterBytes( Scene scene, byte[] font ) => DocumentRaster.Render( scene, White,
        new( new( CanvasWidth, CanvasHeight ) ), CanvasWidth, CanvasHeight, _ => null, _ => null, font );

    private static void WritePdf( ProofOptions options, Scene scene, byte[] font, CancellationToken cancellation )
    {
        var bytes = DocumentPdf.Render( [new( scene, White, new( new( CanvasWidth, CanvasHeight ) ) )],
            "Pressure width proof", 1, _ => null, _ => null, DateTimeOffset.UnixEpoch, font, cancellation );
        var path = Path.Combine( options.Output, PdfName );
        File.WriteAllBytes( path, bytes );
    }

    private static async Task<JsonObject> RasterPdf( ProofOptions options, CancellationToken cancellation )
    {
        var path = Path.Combine( options.Output, PdfName );
        var prefix = Path.Combine( options.Output, PdfRaster );
        var raster = await ToolProcess.Run( PdfToPpm, ["-png", "-singlefile", "-r", "72", path, prefix], cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( raster.ExitCode == 0, "Poppler could not rasterize the pressure PDF: " + raster.Error );
        using var image = Png.Load( prefix + StorageNames.Png );
        var widths = Widths( image );
        Proof.Require( ExpectedWidths( widths ), "The exported PDF lost the taper: " + widths );

        return WidthFacts( widths );
    }

    private static JsonObject NegativeControl( ProofOptions options, Scene scene, byte[] font )
    {
        var ink = ( StrokeShape ) scene.Shapes.Single( );
        var ordinary = scene with { Shapes = [ink with { Pressure = null }] };
        var path = Path.Combine( options.Output, "negative-control.png" );
        File.WriteAllBytes( path, RasterBytes( ordinary, font ) );
        using var image = Png.Load( path );
        var widths = Widths( image );
        Proof.Require( !ExpectedWidths( widths ), "The width check accepted an ordinary full-width stroke." );

        return WidthFacts( widths );
    }

    private static JsonObject MeasureStorage( SkiaTextLayoutEngine text, ProofClock clock )
    {
        var app = Controller( text, clock );
        var samples = Enumerable
            .Range( 0, LongStrokePoints )
            .Select( index => new Point2( 100 + index, index % 2 ) )
            .ToArray( );
        Draw( app, samples );
        var stroke = ( StrokeShape ) app.State.Scene.Shapes.Single( );
        Proof.Require( stroke.Points.Length == LongStrokePoints && stroke.Pressure?.Length == LongStrokePoints, "Long ink lost pressure samples." );
        var bytes = SessionCodec.Encode( app.State.Session, 1, AssetDirectory, DateTimeOffset.UnixEpoch );
        Proof.Require( bytes.LongLength < StorageLimits.SessionRootBytes, "Long pressure ink exceeds the storage cap." );
        Proof.Require( SessionCodec.Decode( bytes ).Success, "The long pressure session did not decode." );

        return new JsonObject { ["points"] = LongStrokePoints, ["session_bytes"] = bytes.Length, ["limit_bytes"] = StorageLimits.SessionRootBytes };
    }

    private static (int Thin, int Thick) Widths( SKBitmap image ) => (ColumnWidth( image, ThinColumn ), ColumnWidth( image, ThickColumn ));

    private static int ColumnWidth( SKBitmap image, int x )
    {
        var width = 0;
        for ( var y = 0; y < image.Height; y++ )
        {
            var color = image.GetPixel( x, y );
            if ( color.Red < DarkThreshold && color.Alpha >= DarkThreshold )
            {
                width++;
            }
        }

        return width;
    }

    private static bool ExpectedWidths( (int Thin, int Thick) widths ) => Math.Abs( widths.Thin - ThinWidth ) <= WidthTolerancePixels &&
                                                                       Math.Abs( widths.Thick - ThickWidth ) <= WidthTolerancePixels;

    private static JsonObject WidthFacts( (int Thin, int Thick) widths ) => new( ) { ["thin_px"] = widths.Thin, ["thick_px"] = widths.Thick };

    private sealed class ProofClock : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp( ) => _ticks;

        internal void Advance( int milliseconds ) => _ticks += TimeSpan.FromMilliseconds( milliseconds ).Ticks;
    }
}
