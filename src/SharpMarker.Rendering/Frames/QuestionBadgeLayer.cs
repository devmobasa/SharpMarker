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

    private readonly record struct HoverPlate( SKPicture Picture, Rect2 Damage, Affine2 Transform );

    private QuestionMarksVisual? _marks;

    private (int Width, int Height, float Scale) _output;

    private SKPicture? _picture;

    private List<Rect2> _bounds = [];

    private List<HoverPlate> _plates = [];

    private int? _hovered;

    internal bool Visible => _marks is not null;

    internal void Update( QuestionMarksVisual? marks, SKSizeI output, float scale, SkiaTextLayoutEngine text, DamageRegions damage )
    {
        var hovered = marks?.HoveredBadgeIndex;
        if ( ReferenceEquals( _marks?.Badges, marks?.Badges ) && (marks is null || _output == (output.Width, output.Height, scale)) )
        {
            UpdateHover( hovered, damage );

            return;
        }

        // Build before committing the key so a failed rebuild can be retried.
        var (picture, bounds, plates) = marks is null ? (null, [], []) : Record( marks, output, scale, text );
        UpdateHover( null, damage );

        foreach ( var area in _bounds )
        {
            damage.Add( area );
        }

        foreach ( var area in bounds )
        {
            damage.Add( area );
        }

        DisposePictures( );
        _picture = picture;
        _bounds = bounds;
        _plates = plates;
        _marks = marks;
        _output = (output.Width, output.Height, scale);

        UpdateHover( hovered, damage );
    }

    private void UpdateHover( int? hovered, DamageRegions damage )
    {
        if ( _hovered == hovered )
        {
            return;
        }

        if ( _hovered is { } previous )
        {
            damage.Add( _plates[previous].Damage );
        }

        if ( hovered is { } current )
        {
            damage.Add( _plates[current].Damage );
        }

        _hovered = hovered;
    }

    private static (SKPicture? Picture, List<Rect2> Bounds, List<HoverPlate> Plates) Record(
        QuestionMarksVisual marks, SKSizeI output, float scale, SkiaTextLayoutEngine text )
    {
        if ( marks.Badges.Count == 0 )
        {
            return (null, [], []);
        }

        var badges = MarkBadges.Prepare( marks.Badges );
        var toOutput = marks.ToScreen.Then( Affine2.Scale( scale, scale ) );
        var bounds = new List<Rect2>( badges.Count );
        var plates = new List<HoverPlate>( badges.Count );
        using var recorder = new SKPictureRecorder( );
        var canvas = recorder.BeginRecording( SKRect.Create( output.Width, output.Height ) );
        canvas.Translate( toOutput.Dx, toOutput.Dy );
        canvas.Scale( toOutput.M11, toOutput.M22 );

        try
        {
            PaintNotes( canvas, marks, text, bounds, toOutput );
            RecordPlates( canvas, badges, toOutput, bounds, plates );

            return (recorder.EndRecording( ), bounds, plates);
        }
        catch
        {
            DisposePlates( plates );

            throw;
        }
    }

    private static void RecordPlates( SKCanvas canvas, List<MarkBadge> badges, Affine2 toOutput, List<Rect2> bounds, List<HoverPlate> plates )
    {
        using var recorder = new SKPictureRecorder( );
        using var font = new SKFont( SKTypeface.Default ) { Embolden = true };
        using var paint = new SKPaint { IsAntialias = true };

        foreach ( var badge in badges )
        {
            var area = badge.Bounds.Inflate( 1 );
            var plate = recorder.BeginRecording( new SKRect( area.Left, area.Top, area.Right, area.Bottom ) );
            MarkBadges.DrawBadge( plate, font, paint, badge );

            var transform = QuestionMarksVisual.HoverTransform( badge.Bounds ).Then( toOutput );
            var picture = recorder.EndRecording( );
            plates.Add( new( picture, DamageBounds( transform.Transform( badge.Bounds ) ), transform ) );

            canvas.DrawPicture( picture );
            bounds.Add( DamageBounds( toOutput.Transform( badge.Bounds ) ) );
        }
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

        var basePainted = PaintBase( canvas, damage );
        var hoverPainted = PaintHover( canvas, damage );

        return basePainted || hoverPainted ? 1 : 0;
    }

    private bool PaintBase( SKCanvas canvas, DamageRegions damage )
    {
        foreach ( var area in _bounds )
        {
            if ( damage.Overlaps( area ) )
            {
                canvas.DrawPicture( _picture );

                return true;
            }
        }

        return false;
    }

    private bool PaintHover( SKCanvas canvas, DamageRegions damage )
    {
        if ( _hovered is not { } index || !damage.Overlaps( _plates[index].Damage ) )
        {
            return false;
        }

        var plate = _plates[index];
        using var clip = new CanvasScope( canvas );
        canvas.Translate( plate.Transform.Dx, plate.Transform.Dy );
        canvas.Scale( plate.Transform.M11, plate.Transform.M22 );
        canvas.DrawPicture( plate.Picture );

        return true;
    }

    private static void DisposePlates( List<HoverPlate> plates )
    {
        foreach ( var plate in plates )
        {
            plate.Picture.Dispose( );
        }
    }

    private void DisposePictures( )
    {
        _picture?.Dispose( );
        DisposePlates( _plates );
    }

    public void Dispose( ) => DisposePictures( );
}
