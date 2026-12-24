using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

public sealed partial class ShapePainter
{
    public void Paint( SKCanvas canvas, Shape source, ShapePreviewVisual? preview = null ) => Paint( canvas, source, preview, null );

    /// <summary>
    /// Paints a shape; a committed pressure stroke painted onto the composer's <paramref name="output"/> is laid down from its image there.
    /// </summary>
    private void Paint( SKCanvas canvas, Shape source, ShapePreviewVisual? preview, CommittedOutput? output )
    {
        _stop.ThrowIfCancellationRequested( );
        if ( _failed.IsLeftOut( source ) )
        {
            return;
        }

        if ( preview is StrokeEraseVisual ink && ink.Pieces.TryGetValue( source.Id, out var pieces ) )
        {
            foreach ( var piece in pieces )
            {
                Paint( canvas, piece );
            }

            return;
        }

        try
        {
            PaintCore( canvas, source, preview, output );
        }
        catch ( Exception error ) when ( _failed.Keeps( error ) )
        {
            // A failing preview of any kind falls back to the committed shape; only a shape that fails as committed is set aside. A redaction is
            // covered where it was to be shown, as what it hides may be moving with it.
            if ( _failed.TryReplace( source, PreviewShape( source, preview ), PreviewTargets( preview, source.Id ) ? preview : null, error ) )
            {
                Paint( canvas, source, RedactionKind.Hides( source ) ? preview : null );
            }
        }
    }

    private void PaintCore( SKCanvas canvas, Shape source, ShapePreviewVisual? preview, CommittedOutput? output )

    {
        _owner.Check( );
        var shape = PreviewShape( source, preview );
        if ( shape is null )
        {
            return;
        }

        using var canvasScope = new CanvasScope( canvas );
        if ( preview is MoveVisual move && move.Targets.Contains( source.Id ) )
        {
            canvas.Translate( move.Offset.X, move.Offset.Y );
        }

        // A shape being moved is drawn where it goes, and its halo looks at what lies beneath it there.
        _halo.Shift = preview is MoveVisual moving && moving.Targets.Contains( source.Id ) ? moving.Offset : default;

        var local = LocalBounds( shape );

        canvas.Translate( shape.Placement.Origin.X, shape.Placement.Origin.Y );
        if ( shape is not CalloutShape )
        {
            canvas.RotateDegrees( shape.Placement.Rotation * 180 / MathF.PI, local.Center.X, local.Center.Y );
        }

        SetStyle( _paint, shape.Style, Highlighter( shape ) );
        switch ( shape )
        {
            case ImageShape image:
                PaintImage( canvas, image.Asset, image.Crop, RenderPrimitives.Rect( local ), shape.Style.Opacity );

                break;
            case TextShape text:
                PaintText( canvas, text, local );

                break;
            case RedactionShape redaction:
                _redaction.Paint( canvas, redaction, local );

                break;
            case StampShape stamp:
                _paint.StrokeWidth = MathF.Min( stamp.Style.Width, stamp.Size * StampGlyphPaths.MaximumStrokeShare );
                PaintPath( canvas, shape, _geometry.Path( shape, Colors.Rimmed ) );

                break;
            case CalloutShape callout:
                // The ring stays a badge's outline, at most a third of its radius, so a thick pen width never covers the number.
                _paint.StrokeWidth = MathF.Min( callout.Style.Width, callout.Radius / 3 );
                PaintPath( canvas, shape, _geometry.Path( shape, Colors.Rimmed ) );
                _paint.Style = SKPaintStyle.Fill;
                var ring = Ink( callout.Style.Stroke );
                var labelInk = callout.Style.Fill is { } fill ? InkColors.HaloColor( Ink( fill ) ) : ring;

                if ( callout.Style.Fill is not null )
                {
                    _paint.Style = SKPaintStyle.Stroke;
                    var border = callout.Style.Stroke == callout.Style.Fill ? labelInk : ring;
                    _paint.Color = RenderPrimitives.Color( border, callout.Style.Opacity );
                    canvas.DrawPath( _geometry.Path( shape, Colors.Rimmed ), _paint );
                    _paint.Style = SKPaintStyle.Fill;
                }

                _paint.Color = RenderPrimitives.Color( labelInk, callout.Style.Opacity );
                var labelStyle = CalloutLabelStyle( callout );
                var label = LabelNumber( callout.Number );
                var layout = _text.Layout( label, labelStyle, null );
                _text.Draw( canvas, label, labelStyle, null, new( -layout.Size.Width / 2, -layout.Size.Height / 2 ), _paint );

                break;
            default:
                PaintPath( canvas, shape, _geometry.Path( shape, Colors.Rimmed ), output );
                if ( shape is ArrowShape { Label: { } number } arrow )
                {
                    PaintArrowLabel( canvas, arrow, number );
                }

                break;
        }

        canvas.Restore( );
    }

    /// <summary>A numbered arrow carries a badge like a callout's: a circle in the arrow's colour with contrasting digits.</summary>
    private void PaintArrowLabel( SKCanvas canvas, ArrowShape arrow, int number )
    {
        var style = ArrowLabelStyle( arrow );
        var text = LabelNumber( number );
        var layout = _text.Layout( text, style, null );
        var (center, radius) = ArrowCurveGeometry.Badge( arrow, layout.Size );
        var fill = Ink( arrow.Style.Stroke );
        var light = fill.IsLight( );
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = SKColors.White.WithAlpha( ( byte ) MathF.Round( arrow.Style.Opacity * 255 ) );
        canvas.SaveLayer( RenderPrimitives.Rect( ArrowCurveGeometry
            .LabelBox( arrow, layout.Size )
            .Inflate( 1 ) ), _paint );

        _paint.Color = RenderPrimitives.Color( fill with { A = 255 } );
        canvas.DrawCircle( center.X, center.Y, radius, _paint );
        _paint.Color = light ? SKColors.Black : SKColors.White;
        _text.Draw( canvas, text, style, null, new( center.X - layout.Size.Width / 2, center.Y - layout.Size.Height / 2 ), _paint );
        canvas.Restore( );
    }

    internal void SetStyle( SKPaint paint, Style style, bool highlighter = false )
    {
        paint.Shader = null;
        paint.ImageFilter = null;
        paint.BlendMode = SKBlendMode.SrcOver;
        paint.Color = RenderPrimitives.Color( Ink( style.Stroke, highlighter ), style.Opacity );
        paint.StrokeWidth = style.Width;
        paint.StrokeCap = ShapeGeometryCache.StrokeCap( style.Cap );
        paint.StrokeJoin = style.Join switch
        {
            LineJoin.Miter => SKStrokeJoin.Miter,
            LineJoin.Bevel => SKStrokeJoin.Bevel,
            _ => SKStrokeJoin.Round
        };
    }

    /// <summary>A board darker than this, about a third of white, makes a translucent highlighter over it turn muddy.</summary>
    private const int DarkBoardBrightness = 90_000;

    /// <summary>
    /// A translucent highlighter over a dark board shows mostly the board and turns muddy, so there it is drawn twice as opaque.
    /// The document is painted again whenever the background changes.
    /// </summary>
    internal float StrokeOpacity( Shape shape ) => shape is StrokeShape { Kind: StrokeKind.Highlighter } &&
                                                  Background.Board is { } board &&
                                                  board.Brightness( ) < DarkBoardBrightness
        ? MathF.Min( 1, shape.Style.Opacity * 2 )
        : shape.Style.Opacity;

    private void PaintPath( SKCanvas canvas, Shape shape, SKPath path, CommittedOutput? output = null )
    {
        if ( shape is StrokeShape { Pressure: not null } pressure )
        {
            PaintPressure( canvas, output, pressure, path );

            return;
        }

        PaintHalo( canvas, shape, path );
        if ( shape.Style.Fill is { } fill && shape is RectangleShape or EllipseShape or PolygonShape or CalloutShape )
        {
            _paint.Style = SKPaintStyle.Fill;
            _paint.Color = RenderPrimitives.Color( Ink( fill ), shape.Style.Opacity );
            canvas.DrawPath( path, _paint );
        }

        _paint.Color = RenderPrimitives.Color( Ink( shape.Style.Stroke, Highlighter( shape ) ), StrokeOpacity( shape ) );
        if ( shape is ArrowShape )
        {
            _paint.Style = SKPaintStyle.Fill;
            canvas.DrawPath( path, _paint );

            return;
        }

        _paint.Style = SKPaintStyle.Stroke;
        if ( shape is StrokeShape { Points.Length: 1 } dot )
        {
            _paint.Style = SKPaintStyle.Fill;
            canvas.DrawCircle( dot.Points[0].X, dot.Points[0].Y, shape.Style.Width / 2, _paint );
        }
        else
        {
            canvas.DrawPath( path, _paint );
        }
    }

    /// <summary>
    /// A background is the padded, rounded card that is also the shape's local frame. The halo is black over light and white over dark: the
    /// text's colour, or in the background view what lies under the text.
    /// </summary>
    private void PaintText( SKCanvas canvas, TextShape text, Rect2 frame )
    {
        if ( text.TextStyle.Background is { } background )
        {
            _paint.Style = SKPaintStyle.Fill;
            _paint.Color = RenderPrimitives.Color( Ink( background ), text.Style.Opacity );
            var radius = TextBackdrop.CornerRadius( text.TextStyle );
            canvas.DrawRoundRect( RenderPrimitives.Rect( frame ), radius, radius, _paint );
        }

        var ink = Colors.Text( text.Style.Stroke, text.TextStyle.Background, Background, text.Style.Opacity );
        if ( text.TextStyle.Halo )
        {
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 3;
            var under = TextHaloContrast( text, frame, ink );
            var light = under.IsLight( );
            _paint.Color = (light ? SKColors.Black : SKColors.White).WithAlpha( ( byte ) MathF.Round( 180 * text.Style.Opacity ) );
            _text.Draw( canvas, text.Text, text.TextStyle, text.WrapWidth, default, _paint );
        }

        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = RenderPrimitives.Color( ink, text.Style.Opacity );
        _text.Draw( canvas, text.Text, text.TextStyle, text.WrapWidth, default, _paint );
    }

    internal void PaintImage( SKCanvas canvas, AssetId asset, Rect2? crop, SKRect destination, float opacity = 1 )
    {
        var image = Image( asset, crop, canvas.TotalMatrix.MapRect( destination ) );
        if ( image is null && _source.IsPending( asset ) )
        {
            return;
        }

        DrawImage( canvas, image, crop is { } part ? InCopy( part, CopyScale( asset ) ) : null, destination, opacity );
    }

    /// <summary>A crop, which is in the picture's own pixels, in those of a copy of it.</summary>
    private static Rect2 InCopy( Rect2 crop, Vector2 scale ) =>
        new( crop.Left * scale.X, crop.Top * scale.Y, crop.Right * scale.X, crop.Bottom * scale.Y );

    private void DrawImage( SKCanvas canvas, SKImage? image, Rect2? crop, SKRect destination, float opacity )
    {
        if ( image is null )
        {
            MissingImage( canvas, destination );

            return;
        }

        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = SKColors.White.WithAlpha( ( byte ) MathF.Round( opacity * 255 ) );
        var source = crop is { } rectangle ? RenderPrimitives.Rect( rectangle ) : SKRect.Create( image.Width, image.Height );
        if ( Pdf is { } pdf )
        {
            pdf.Draw( canvas, image, source, destination, _paint );

            return;
        }

        PaintDecodedImage( canvas, image, source, destination, _paint );
    }

    internal static void PaintDecodedImage( SKCanvas canvas, SKImage image, SKRect source, SKRect destination, SKPaint paint )
    {
        var matrix = canvas.TotalMatrix;
        var mapped = matrix.MapRect( destination );
        var unrotated = matrix is { SkewX: 0, SkewY: 0 };
        var exact = unrotated &&
                    MathF.Abs( mapped.Width - source.Width ) <= 1f / 1024 &&
                    MathF.Abs( mapped.Height - source.Height ) <= 1f / 1024 &&
                    MathF.Abs( mapped.Left - MathF.Round( mapped.Left ) ) <= 1f / 1024 &&
                    MathF.Abs( mapped.Top - MathF.Round( mapped.Top ) ) <= 1f / 1024;

        var antialiasing = paint.IsAntialias;
        paint.IsAntialias = antialiasing && !exact;
        var sampling = exact
            ? new SKSamplingOptions( SKFilterMode.Nearest )
            : new SKSamplingOptions( SKFilterMode.Linear,
                mapped.Width < source.Width / 2 || mapped.Height < source.Height / 2 ? SKMipmapMode.Linear : SKMipmapMode.None );

        canvas.DrawImage( image, source, destination, sampling, paint );
        paint.IsAntialias = antialiasing;
    }
}
