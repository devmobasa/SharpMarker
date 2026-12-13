using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

public sealed partial class ShapePainter
{
    /// <summary>Paints the ink being drawn: all of it, or with <paramref name="region"/>, the part of the scene repainted.</summary>
    internal void PaintInk( SKCanvas canvas, InkVisual ink, Rect2? region = null ) => _liveInk.Paint( canvas, ink, region );

    internal void InvalidateImages( AssetId? asset = null )
    {
        _redaction.ForgetProcessed( );

        // Halos auto found over a picture or a frozen desktop are looked at again over its new pixels.
        _halo.ForgetHalos( );
        _halo.ForgetTextGrounds( );
        _liveInk.ForgetHalos( );
        if ( _backdrop.IsDroppedBy( asset ) )
        {
            MoveBackdrop( BackgroundImageMemo.Nothing );
        }

        if ( asset is { } id )
        {
            _images.Remove( id );
        }
    }

    internal void PaintBackgroundImage( SKCanvas canvas, AssetId asset, SKRect destination ) =>
        DrawImage( canvas, BackgroundImage( asset ), null, destination, 1 );

    /// <summary>
    /// Paints another monitor's frozen tile where that monitor stands, for a filter near the seam. It is held as the images of shapes are, in
    /// their cache and budget: through the background slot it would let go of this monitor's own frozen desktop, which the next retain then
    /// leaves waiting for pixels that have already come.
    /// </summary>
    internal void PaintNeighbourTile( SKCanvas canvas, AssetId asset, SKRect destination ) => DrawImage( canvas, Image( asset ), null, destination, 1 );

    internal SKImage? BackgroundImage( AssetId asset )
    {
        if ( _source.Lends )
        {
            return _source.Borrowed( asset );
        }

        // The image held is let go before the next is decoded: a decode that throws then leaves none, not the old one disposed.
        if ( !_backdrop.Holds( asset ) )
        {
            MoveBackdrop( BackgroundImageMemo.Nothing );
            MoveBackdrop( BackgroundImageMemo.Of( asset, Decode( asset ) ) );
        }

        return _backdrop.ImageOf( asset );
    }

    /// <summary>Moves the background memo to <paramref name="next"/>, disposing the image it held; moving to the state held changes nothing.</summary>
    private void MoveBackdrop( BackgroundImageMemo next )
    {
        if ( ReferenceEquals( next, _backdrop ) )
        {
            return;
        }

        if ( _backdrop is BackgroundImageMemo.Decoded held )
        {
            held.Image.Dispose( );
        }

        _backdrop = next;
    }

    internal Size2? ImageSize( AssetId asset ) => Image( asset ) is { } image ? new( image.Width, image.Height ) : null;

    /// <summary>An image this painter has already decoded, without decoding it or changing which background it holds.</summary>
    internal SKImage? Decoded( AssetId asset ) => _backdrop.ImageOf( asset ) ?? (_images.TryGet( asset, out var image ) ? image : null);

    public static bool DependsOnBelow( Shape shape ) => shape is RedactionShape { Mode: RedactionMode.Blur or RedactionMode.Pixelate };

    internal bool CanClipUnchanged( Shape shape, ShapePreviewVisual? preview, bool settled ) =>
        settled && CanRasterizePressure( shape, preview ) || CanClipProcessedRedaction( shape, preview );

    private bool CanRasterizePressure( Shape shape, ShapePreviewVisual? preview ) =>
        _pressure.Enabled && shape is StrokeShape { Pressure: not null } && !PreviewTargets( preview, shape.Id );

    private bool CanClipProcessedRedaction( Shape shape, ShapePreviewVisual? preview ) => PreviewShape( shape, preview ) is RedactionShape
    {
        Mode: RedactionMode.Blur or RedactionMode.Pixelate, Placement.Rotation: 0, Area.Kind: RedactionAreaKind.Rectangle
    };

    /// <summary>An ink colour as the profile shows it over the background as shown.</summary>
    internal Rgba Ink( Rgba color, bool highlighter = false ) => Colors.Ink( color, Background, highlighter );

    internal static bool Highlighter( Shape shape ) => shape is StrokeShape { Kind: StrokeKind.Highlighter };

    public Rect2 PaintedBounds( Shape shape )
    {
        _owner.Check( );
        if ( _geometry.TryGetBounds( shape, out var painted, out _ ) )
        {
            return painted;
        }

        if ( ComputedBounds( shape ) is not { } computed )
        {
            return new( 0, 0, 0, 0 );
        }

        _geometry.KeepBounds( shape, computed.Painted, computed.Local );

        return computed.Painted;
    }

    /// <summary>The shape's own local bounds, as kept with its painted bounds, so painting it does not work them out again.</summary>
    private Rect2 LocalBounds( Shape shape )
    {
        if ( _geometry.TryGetBounds( shape, out _, out var local ) )
        {
            return local;
        }

        return _kinds
            .For( shape )
            .LocalBounds( shape, _context );
    }

    /// <summary>
    /// The painted and local bounds worked out afresh; none for a shape set aside, or one set aside now because they cannot be worked out.
    /// </summary>
    private (Rect2 Painted, Rect2 Local)? ComputedBounds( Shape shape )
    {
        if ( IsQuarantined( shape ) )
        {
            return null;
        }

        try
        {
            return ComputePaintedBounds( shape );
        }
        catch ( Exception error ) when ( _onFailure is not null && error is not OperationCanceledException && !IsOutOfMemory( error ) )
        {
            Quarantine( shape, error );

            return null;
        }
    }

    private (Rect2 Painted, Rect2 Local) ComputePaintedBounds( Shape shape )
    {
        var local = _kinds
            .For( shape )
            .LocalBounds( shape, _context );

        var bounds = shape
            .Placement.Transform( local )
            .Transform( local );

        if ( shape is TextShape text )
        {
            var ink = _text.InkBounds( text.Text, text.TextStyle, text.WrapWidth );
            var painted = text.TextStyle.Background is null ? ink : ink.Union( local );
            bounds = shape
                .Placement.Transform( local )
                .Transform( painted );
        }

        // A halo is the stroke widened by its reach on each side, so square caps and mitres reach as far as that wider stroke does.
        var width = shape.Style.Width + 2 * HaloPadding( shape );
        var reach = width * (shape.Style.Cap == LineCap.Square || shape is RectangleShape && shape.Style.Join == LineJoin.Miter ? 0.7072f : 0.5f);
        if ( shape.Style.Join == LineJoin.Miter && shape is StrokeShape or PolygonShape or ArrowShape )
        {
            reach = width * 4;
        }

        var padding = reach + 0.5f;
        if ( shape is TextShape label )
        {
            padding = label.TextStyle.Halo ? 4 : 1;
        }

        if ( shape is RedactionShape redaction )
        {
            var factor = MathF.Max( 1,
                MathF.Max( MathF.Sqrt( redaction.Area.Size.Width * redaction.Area.Size.Height / 8_000_000f ),
                    MathF.Max( redaction.Area.Size.Width / 16176, redaction.Area.Size.Height / 16176 ) ) );

            padding = redaction.Mode == RedactionMode.Blur ? RedactionFilter.Padding( redaction.Strength ) * factor + 1 : 1;
        }

        return (bounds.Inflate( padding ), local);
    }

    public void PaintDocument( SKCanvas canvas, DocumentVisual document, Viewport viewport, Rect2? deviceClip = null, float scale = 1 ) =>
        PaintDocumentCore( canvas, document, viewport, deviceClip, scale, null, null );

    /// <summary>
    /// Repaints the shapes that overlap <paramref name="damage"/> onto the composer's <paramref name="output"/>, where committed pressure
    /// strokes are laid down from images of it. Only unchanged pressure strokes before <paramref name="pressurePrefix"/> may cross the cleared area.
    /// </summary>
    internal void PaintDamagedDocument( SKCanvas canvas, DocumentVisual document, Viewport viewport, float scale, SKImageInfo output,
        DamageClip damage, int pressurePrefix = 0 ) => PaintDocumentCore( canvas, document, viewport, null, scale, output, damage, pressurePrefix );

    private void PaintDocumentCore( SKCanvas canvas, DocumentVisual document, Viewport viewport, Rect2? deviceClip, float scale, SKImageInfo? output,
        DamageClip? damage, int pressurePrefix = 0 )
    {
        _owner.Check( );
        _redaction.Document = document;
        var regions = damage?.Regions;
        using var canvasScope = new CanvasScope( canvas );
        canvas.Scale( scale );
        canvas.Translate( viewport.Origin.X, viewport.Origin.Y );
        canvas.Scale( viewport.Zoom );
        for ( var index = 0; index < document.Nodes.Length; index++ )
        {
            _stop.ThrowIfCancellationRequested( );
            _redaction.Below = index;
            var node = document.Nodes[index];
            var shape = ( Shape ) node.Payload;
            var bounds = PreviewBounds( shape, document.Preview );
            if ( bounds is null ||
                 deviceClip is { } clip &&
                 viewport
                     .ToScreen( bounds.Value )
                     .Intersect( clip ) is null ||
                 regions is not null && !regions.Overlaps( DeviceRect( viewport.ToScreen( bounds!.Value ), scale ) ) )
            {
                continue;
            }

            // A committed shape painted onto the output may be laid down from a kept image; one that a preview changes is filled as it changes.
            var committed = OutputFor( output, document.Preview, shape, index < pressurePrefix ? damage : null );
            if ( damage is { } filterClip && CanClipProcessedRedaction( shape, document.Preview ) )
            {
                // Cached filters replace pixels. Preserve unchanged shapes above them outside damage.
                using var filterScope = new CanvasScope( canvas );
                filterClip.ApplyToTransformedCanvas( canvas );
                Paint( canvas, shape, document.Preview, committed );
            }

            else
            {
                Paint( canvas, shape, document.Preview, committed );
            }
        }

        if ( document.Draft is { } draft )
        {
            _redaction.Below = document.Nodes.Length;
            var bounds = PaintedBounds( draft );
            if ( (deviceClip is null ||
                  viewport
                      .ToScreen( bounds )
                      .Intersect( deviceClip.Value ) is not null) &&
                 (regions is null || regions.Overlaps( DeviceRect( viewport.ToScreen( bounds ), scale ) )) )
            {
                Paint( canvas, draft );
            }
        }

        canvas.Restore( );
    }

    private readonly record struct CommittedOutput( SKImageInfo Info, DamageClip? Clip );

    private CommittedOutput? OutputFor( SKImageInfo? output, ShapePreviewVisual? preview, Shape shape, DamageClip? damage )
    {
        if ( output is null || !CanRasterizePressure( shape, preview ) )
        {
            return null;
        }

        return new( output.Value, damage );
    }

    private static Rect2 DeviceRect( Rect2 bounds, float scale ) => new( MathF.Floor( bounds.Left * scale ), MathF.Floor( bounds.Top * scale ),
        MathF.Ceiling( bounds.Right * scale ), MathF.Ceiling( bounds.Bottom * scale ) );

    private bool IsQuarantined( Shape shape ) => _quarantined.TryGetValue( shape.Id, out var failed ) && ReferenceEquals( failed, shape );

    private static bool IsOutOfMemory( Exception error ) => error is OutOfMemoryException ||
                                                            error is AggregateException aggregate && aggregate.InnerExceptions.Any( IsOutOfMemory );

    private void Quarantine( Shape shape, Exception error )
    {
        _quarantined[shape.Id] = shape;
        _onFailure!( shape.Id, error );
    }
}
