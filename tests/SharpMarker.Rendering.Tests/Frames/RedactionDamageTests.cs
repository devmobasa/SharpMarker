using System.Collections.Immutable;
using CsCheck;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// Redactions added, moved, removed and dragged over filters, ink with halos and each other, repainted in part and compared with what a new
/// composer paints in full. A halo or a filter answers to redactions that lie beside or above it, although its own shape stays as it is.
/// </summary>
public sealed class RedactionDamageTests
{
    private const int Iterations = 30;

    private const string DumpName = "redaction";

    private const string InkNode = "ink";

    /// <summary>A stroke held still while it is being drawn, which is kept painted from frame to frame.</summary>
    private static readonly DisplayNode Ink = LiveInk( );

    /// <summary>One edit or drag of the page: what it does, which redaction it takes, and where to.</summary>
    private readonly record struct Step( int Operation, int Target, int X, int Y );

    [Theory]
    [InlineData( 1f )]
    [InlineData( 1.5f )]
    public void ChangedRedactionsRepaintTheHalosAndFiltersBesideThem( float scale ) => Gen
        .Select( Gen.Int[0, 6], Gen.Int[0, 20], Gen.Int[0, 300], Gen.Int[0, 200], ( operation, target, x, y ) => new Step( operation, target, x, y ) )
        .Array[4, 10]
        .Sample( steps => Exercise( steps, scale ), iter: Iterations );

    private static void Exercise( Step[] steps, float scale )
    {
        var png = RedactedPage.Png( Beneath.Original );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var partial = Composer( text, png );
        using var actual = new SKBitmap( ( int ) (RedactedPage.Width * scale), ( int ) (RedactedPage.Height * scale) );
        using var expected = new SKBitmap( actual.Info );
        var viewport = new Viewport( new( RedactedPage.Width, RedactedPage.Height ) ) { Frozen = new( RedactedPage.Picture, true ) };
        var shapes = Page( );
        foreach ( var step in steps )
        {
            var preview = step.Operation == 6 ? Drag( shapes, step ) : null;
            shapes = Apply( shapes, step );
            var frame = ComposerTests.Frame( shapes, step.Target % 4 == 0 ? null : Ink, preview, backdrop: Backdrop.Live );

            partial.Render( actual, frame, viewport, scale );
            RenderFresh( expected, frame, viewport, scale, png );

            FramePixels.AssertSame( expected, actual, $"Partial/full mismatch after {step}", DumpName );
        }
    }

    [Fact]
    public void ARedactionAddedBesideInkBeingDrawnRepaintsTheHaloOfTheInk( )
    {
        var png = RedactedPage.Png( Beneath.Original );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var partial = Composer( text, png );
        using var actual = new SKBitmap( ( int ) RedactedPage.Width, ( int ) RedactedPage.Height );
        using var expected = new SKBitmap( actual.Info );
        var viewport = new Viewport( new( RedactedPage.Width, RedactedPage.Height ) ) { Frozen = new( RedactedPage.Picture, true ) };
        var redacted = ComposerTests.Frame( [Redaction( RedactionMode.Secure, 16, 10 )], Ink, backdrop: Backdrop.Live );

        partial.Render( actual, ComposerTests.Frame( [], Ink, backdrop: Backdrop.Live ), viewport );
        partial.Render( actual, redacted, viewport );
        RenderFresh( expected, redacted, viewport, 1, png );

        FramePixels.AssertSame( expected, actual, "The halo beside the redaction", DumpName );
    }

    /// <summary>
    /// Antialiasing is off, as Skia smooths edges a little differently under another clip. The fill and the clip of a redaction, and the border
    /// of one that hides content, are smoothed all the same.
    /// </summary>
    private static FrameComposer Composer( SkiaTextLayoutEngine text, byte[] png ) =>
        new( text, _ => png, colors: ( ) => RedactedPage.Halos, antialiasing: ( ) => false );

    private static void RenderFresh( SKBitmap target, ImmutableArray<DisplayNode> frame, Viewport viewport, float scale, byte[] png )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = Composer( text, png );
        composer.Render( target, frame, viewport, scale, forceFull: true );
    }

    /// <summary>Two filters, ink with and without pressure, a text and a Secure redaction among them, to change the last one or add others.</summary>
    private static ImmutableArray<Shape> Page( ) =>
    [
        RedactedShapes.PressureStroke( new( 20, 40 ), new( 380, 220 ), RedactedShapes.Dark ),
        Redaction( RedactionMode.Blur, 40, 60 ),
        RedactedShapes.Stroke( new( 20, 200 ), new( 380, 60 ), RedactedShapes.Light ),
        Redaction( RedactionMode.Pixelate, 220, 120 ),
        RedactedShapes.PressureStroke( new( 60, 260 ), new( 340, 30 ), RedactedShapes.Light ),
        RedactedShapes.Text( new( 120, 120 ), "Beside a redaction", RedactedShapes.Dark ),
        Redaction( RedactionMode.Secure, 150, 90 )
    ];

    private static ImmutableArray<Shape> Apply( ImmutableArray<Shape> shapes, Step step )
    {
        var redactions = shapes
            .OfType<RedactionShape>( )
            .ToArray( );

        if ( step.Operation == 0 || redactions.Length == 0 )
        {
            return shapes.Add( Redaction( RedactionMode.Secure, step.X, step.Y ) );
        }

        var target = redactions[step.Target % redactions.Length];
        var place = shapes.IndexOf( target );

        return step.Operation switch
        {
            1 => shapes.Add( Redaction( RedactionMode.Blur, step.X, step.Y ) ),
            2 or 3 => shapes.SetItem( place, target with { Placement = target.Placement with { Origin = new( step.X, step.Y ) } } ),
            4 => shapes.RemoveAt( place ),
            5 => shapes
                .RemoveAt( place )
                .Insert( step.X % shapes.Length, target ),
            _ => shapes
        };
    }

    private static MoveVisual? Drag( ImmutableArray<Shape> shapes, Step step )
    {
        var redaction = shapes
            .OfType<RedactionShape>( )
            .LastOrDefault( );

        return redaction is null ? null : new( new HashSet<ShapeId> { redaction.Id }, new( step.X - 150, step.Y - 100 ), null );
    }

    private static DisplayNode LiveInk( )
    {
        var stroke = RedactedShapes.Stroke( new( 10, 50 ), new( 390, 260 ), RedactedShapes.Dark );

        return new( new( NodeLayer.Live, InkNode, 0 ), new( 0, 0, RedactedPage.Width, RedactedPage.Height ), NodeSpace.World,
            new InkVisual( stroke with { Points = [] }, null, stroke.Points ) { StableCoverage = true } );
    }

    private static RedactionShape Redaction( RedactionMode mode, float left, float top ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( left, top ), 0 ),
        Style = Session
            .Create( )
            .Tools.StyleFor( Tool.Redaction ),
        Area = new( RedactionAreaKind.Rectangle, new( 110, 80 ) ),
        Mode = mode
    };
}
