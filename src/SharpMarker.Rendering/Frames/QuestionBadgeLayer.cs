using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Runtime.Host;
using SkiaSharp;

namespace SharpMarker.Rendering;

/// <summary>Keeps one picture of the badge layer. Its damage never invalidates the retained drawing.</summary>
internal sealed class QuestionBadgeLayer : IDisposable
{
    private QuestionMarksVisual? _marks;

    private (int Width, int Height, float Scale) _output;

    private SKPicture? _picture;

    private List<Rect2> _bounds = [];

    internal bool Visible => _marks is not null;

    internal void Update( QuestionMarksVisual? marks, SKSizeI output, float scale, SkiaTextLayoutEngine text, DamageRegions damage )
    {
        if ( ReferenceEquals( _marks, marks ) && (marks is null || _output == (output.Width, output.Height, scale)) )
        {
            return;
        }

        // Build before committing the key so a failed rebuild can be retried.
        var (picture, bounds) = marks is null ? (null, []) : Record( marks, output, scale, text );

        foreach ( var area in _bounds )
        {
            damage.Add( area );
        }

        foreach ( var area in bounds )
        {
            damage.Add( area );
        }

        _picture?.Dispose( );
        _picture = picture;
        _bounds = bounds;
        _marks = marks;
        _output = (output.Width, output.Height, scale);
    }

    private static (SKPicture? Picture, List<Rect2> Bounds) Record( QuestionMarksVisual marks, SKSizeI output, float scale, SkiaTextLayoutEngine text )
    {
        var native = marks.View.Frozen?.PixelSize ?? new Size2( output.Width, output.Height );
        var view = marks.View.Reset( );
        var toPixels = Affine2.Scale( native.Width / view.Size.Width, native.Height / view.Size.Height );
        var crop = PixelCrop.InViewport( view.Size, ( int ) native.Width, ( int ) native.Height, marks.Region, toPixels );
        if ( crop is not { } pixels )
        {
            return (null, []);
        }

        var kinds = KindCatalog.Create( );
        var context = new ShapeContext( text, id => marks.Assets.GetValueOrDefault( id ) );
        var visible = CaptureMarkGeometry.Read( marks.Shapes, marks.DrawingOrder, kinds, context, view, toPixels, pixels.Bounds );
        var sources = visible
            .Select( static mark => new CaptureBadgeSource( mark.Number, mark.Pixels, mark.Anchor, mark.Shape.Style.Stroke ) );
        var layout = CaptureBadgeLayout.Place( sources, new( pixels.Width, pixels.Height ), toPixels.M22 );
        if ( layout.Count == 0 )
        {
            return (null, []);
        }

        var badges = MarkBadges.Prepare( layout );
        var toOutput = Affine2.Scale( scale / toPixels.M11, scale / toPixels.M22 );
        var offset = new Vector2( pixels.Left, pixels.Top );
        var bounds = DeviceBounds( badges, offset, toOutput );

        using var recorder = new SKPictureRecorder( );
        var canvas = recorder.BeginRecording( SKRect.Create( output.Width, output.Height ) );
        canvas.Scale( toOutput.M11, toOutput.M22 );
        canvas.Translate( offset.X, offset.Y );
        MarkBadges.Paint( canvas, badges );

        return (recorder.EndRecording( ), bounds);
    }

    private static List<Rect2> DeviceBounds( List<MarkBadge> badges, Vector2 offset, Affine2 toOutput )
    {
        var bounds = new List<Rect2>( badges.Count );
        foreach ( var badge in badges )
        {
            var device = toOutput.Transform( badge.Bounds.Translate( offset ) ).Inflate( 1 );
            bounds.Add( new( MathF.Floor( device.Left ), MathF.Floor( device.Top ), MathF.Ceiling( device.Right ), MathF.Ceiling( device.Bottom ) ) );
        }

        return bounds;
    }

    internal int Paint( SKCanvas canvas, DamageRegions damage )
    {
        if ( _picture is null )
        {
            return 0;
        }

        foreach ( var area in _bounds )
        {
            if ( damage.Overlaps( area ) )
            {
                canvas.DrawPicture( _picture );

                return 1;
            }
        }

        return 0;
    }

    public void Dispose( ) => _picture?.Dispose( );
}
