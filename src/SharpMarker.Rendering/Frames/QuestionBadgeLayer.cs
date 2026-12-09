using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Host;
using SkiaSharp;

namespace SharpMarker.Rendering;

/// <summary>Keeps one picture of the badge layer. Its damage never invalidates the retained drawing.</summary>
internal sealed class QuestionBadgeLayer : IDisposable
{
    private const float CaptionFontSize = 13;

    private const float CaptionMaximumWidth = 224;

    private const float CaptionPadding = 5;

    private const float CaptionGap = 4;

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
        if ( marks.Badges.Count == 0 )
        {
            return (null, []);
        }

        var badges = MarkBadges.Prepare( marks.Badges );
        var toOutput = marks.ToScreen.Then( Affine2.Scale( scale, scale ) );
        var bounds = new List<Rect2>( badges.Count );
        using var recorder = new SKPictureRecorder( );
        var canvas = recorder.BeginRecording( SKRect.Create( output.Width, output.Height ) );
        canvas.Translate( toOutput.Dx, toOutput.Dy );
        canvas.Scale( toOutput.M11, toOutput.M22 );
        MarkBadges.Paint( canvas, badges );

        foreach ( var badge in badges )
        {
            bounds.Add( DamageBounds( toOutput.Transform( badge.Bounds ) ) );
        }

        PaintNotes( canvas, marks, text, bounds, toOutput );

        return (recorder.EndRecording( ), bounds);
    }

    private static Rect2 DamageBounds( Rect2 rect )
    {
        var device = rect.Inflate( 1 );

        return new( MathF.Floor( device.Left ), MathF.Floor( device.Top ), MathF.Ceiling( device.Right ), MathF.Ceiling( device.Bottom ) );
    }

    private static void PaintNotes( SKCanvas canvas, QuestionMarksVisual marks, SkiaTextLayoutEngine text, List<Rect2> damage, Affine2 toOutput )
    {
        if ( marks.Scene.QuestionNotes.IsEmpty )
        {
            return;
        }

        using var paint = new SKPaint { IsAntialias = true };
        var viewport = marks.View.Size;
        var raster = new Rect2( -marks.ToScreen.Dx / marks.ToScreen.M11, -marks.ToScreen.Dy / marks.ToScreen.M22,
            (viewport.Width - marks.ToScreen.Dx) / marks.ToScreen.M11, (viewport.Height - marks.ToScreen.Dy) / marks.ToScreen.M22 );

        foreach ( var badge in marks.Badges )
        {
            var id = marks.Marks[badge.Number - 1].Shape.Id;
            if ( marks.Scene.QuestionNotes.TryGetValue( id, out var note ) )
            {
                var box = DrawNote( canvas, badge.Bounds, note, raster, marks.ToScreen.M22, text, paint );
                if ( box is { } shown )
                {
                    damage.Add( DamageBounds( toOutput.Transform( shown ) ) );
                }
            }
        }
    }

    private static Rect2? DrawNote( SKCanvas canvas, Rect2 badge, string note, Rect2 raster, float screenScale, SkiaTextLayoutEngine text, SKPaint paint )
    {
        var ratio = 1 / screenScale;
        var padding = CaptionPadding * ratio;
        var gap = CaptionGap * ratio;
        var wrap = MathF.Min( CaptionMaximumWidth * ratio, raster.Width ) - 2 * padding;
        if ( wrap <= 0 )
        {
            return null;
        }

        var style = new TextStyle( FontNames.Sans, CaptionFontSize * ratio );
        var size = text.Layout( note, style, null ).Size;
        if ( size.Width > wrap )
        {
            size = text.Layout( note, style, wrap ).Size;
        }

        var width = MathF.Min( raster.Width, size.Width + 2 * padding );
        var height = MathF.Min( raster.Height, size.Height + 2 * padding );
        var left = badge.Right + gap;
        if ( left + width > raster.Right )
        {
            left = badge.Left - gap - width;
        }

        left = Math.Clamp( left, raster.Left, raster.Right - width );
        var top = Math.Clamp( badge.Center.Y - height / 2, raster.Top, raster.Bottom - height );
        var box = new Rect2( left, top, left + width, top + height );
        var skBox = new SKRect( box.Left, box.Top, box.Right, box.Bottom );
        paint.Color = new SKColor( 28, 32, 40 );
        canvas.DrawRoundRect( skBox, padding, padding, paint );

        using var clip = new CanvasScope( canvas );
        canvas.ClipRect( skBox );
        paint.Color = SKColors.White;
        text.Draw( canvas, note, style, wrap, new( left + padding, top + padding ), paint );

        return box;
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
