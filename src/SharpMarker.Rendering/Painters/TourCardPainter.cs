using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;
using InteractionTokens = global::SharpMarker.Interaction.Names;

namespace SharpMarker.Rendering.Painters;

/// <summary>The first-run tour's card.</summary>
internal sealed class TourCardPainter( ChromeContext context ) : IDisposable
{
    private readonly SKPaint _paint = new( ) { IsAntialias = true };

    private SKColor Panel => context.Panel;

    private SKColor Ink => context.Ink;

    private SKColor Accent => context.Accent;

    private SKColor AccentText => context.AccentText;

    private SKColor PressedPlate => context.PressedPlate;

    private SKColor Muted => context.Palette.Muted;

    private SKColor Soft => context.Palette.Soft;

    private SKColor KeyChip => context.Palette.KeyChip;

    /// <summary>
    /// A raised panel: where the tour stands in small muted text, the step's title in bold, its text, then a row per task with a ring that
    /// fills with a check once it is done and the key for it at the end; Skip tour quietly at the left and the accent Next at the right.
    /// </summary>
    internal void Paint( SKCanvas canvas, TourCardVisual visual )
    {
        context.ResetPaint( _paint );
        var panel = visual.Panel;
        var box = RenderPrimitives.Rect( panel );
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = new SKColor( 0, 0, 0, 30 );
        canvas.DrawRoundRect( ChromeContext.Inset( box, -4, -4 ), 16, 16, _paint );
        _paint.Color = new SKColor( 0, 0, 0, 90 );
        var core = box;
        core.Offset( 0, 2 );
        canvas.DrawRoundRect( core, 12, 12, _paint );
        _paint.Color = Panel;
        canvas.DrawRoundRect( box, 12, 12, _paint );
        context.Hairline( canvas, _paint, box, 12 );
        context.Text( canvas, _paint, visual.Eyebrow, RenderPrimitives.Rect( TourCardLayout.EyebrowBox( panel ) ), Muted, 11, weight: 600 );
        context.Text( canvas, _paint, visual.Title, RenderPrimitives.Rect( TourCardLayout.TitleBox( panel ) ), Ink, 15, weight: 700 );
        for ( var line = 0; line < visual.Body.Length; line++ )
        {
            context.Text( canvas, _paint, visual.Body[line],
                RenderPrimitives.Rect( TourCardLayout.BodyBox( panel, line ) ), Soft, TourCardLayout.BodyFont.Size );
        }

        for ( var index = 0; index < visual.Tasks.Length; index++ )
        {
            TourTask( canvas, visual.Tasks[index], RenderPrimitives.Rect( TourCardLayout.TaskBox( panel, visual.Body.Length, index ) ) );
        }

        QuietButton( canvas, visual.SkipLabel, TourCardLayout.SkipBox( panel ), visual.Pressed == InteractionTokens.TokenNames.Skip );
        if ( visual.BackLabel is { } back )
        {
            QuietButton( canvas, back, TourCardLayout.BackBox( panel ), visual.Pressed == TourCardButtons.Back );
        }

        if ( visual.LaterLabel is { } later )
        {
            QuietButton( canvas, later, TourCardLayout.LaterBox( panel ), visual.Pressed == TourCardButtons.Later );
        }

        if ( visual.SkipImportLabel is { } skip )
        {
            QuietButton( canvas, skip, TourCardLayout.SkipImportBox( panel ), visual.Pressed == TourCardButtons.SkipImport );
        }

        var next = RenderPrimitives.Rect( TourCardLayout.NextBox( panel ) );
        var pressed = visual.Pressed == TourCardButtons.Next;
        ChromeContext.Plate( canvas, _paint, next, pressed ? PressedPlate : Accent );
        context.Text( canvas, _paint, visual.NextLabel, next, pressed ? Ink : AccentText, 13, LabelAlign.Center, 700 );
    }

    private void QuietButton( SKCanvas canvas, string label, SharpMarker.Domain.Rect2 box, bool pressed )
    {
        var rect = RenderPrimitives.Rect( box );
        if ( pressed )
        {
            ChromeContext.Plate( canvas, _paint, rect, PressedPlate );
        }

        context.Text( canvas, _paint, label, rect, Soft, 13, LabelAlign.Center );
    }

    private void TourTask( SKCanvas canvas, TourTaskVisual task, SKRect row )
    {
        if ( task.ShowCheck )
        {
            ChecklistMark( canvas, task.Done, row );
        }

        _paint.Style = SKPaintStyle.Fill;
        var right = row.Right;
        if ( task.Key is { Length: > 0 } key )
        {
            var width = context.Measure( key, 11, 400 ) + 14;
            var chip = new SKRect( row.Right - width, row.MidY - 10, row.Right, row.MidY + 10 );
            ChromeContext.Plate( canvas, _paint, chip, KeyChip, 4 );
            context.Text( canvas, _paint, key, chip, Soft, 11, LabelAlign.Center );
            right = chip.Left - 8;
        }

        var left = task.ShowCheck ? row.Left + 26 : row.Left;
        context.Text( canvas, _paint, task.Label, new SKRect( left, row.Top, right, row.Bottom ), task.Done ? Muted : Ink, 13 );
    }

    private void ChecklistMark( SKCanvas canvas, bool done, SKRect row )
    {
        var center = new SKPoint( row.Left + 9, row.MidY );
        _paint.Style = done ? SKPaintStyle.Fill : SKPaintStyle.Stroke;
        _paint.StrokeWidth = 1.5f;
        _paint.Color = done ? Accent : Muted;
        canvas.DrawCircle( center, 8, _paint );
        if ( done )
        {
            using var builder = new SKPathBuilder( );
            builder.MoveTo( center.X - 4, center.Y );
            builder.LineTo( center.X - 1, center.Y + 3 );
            builder.LineTo( center.X + 4, center.Y - 3 );
            using var check = builder.Detach( );
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 2;
            _paint.StrokeCap = SKStrokeCap.Round;
            _paint.StrokeJoin = SKStrokeJoin.Round;
            _paint.Color = AccentText;
            canvas.DrawPath( check, _paint );
            _paint.StrokeCap = SKStrokeCap.Butt;
            _paint.StrokeJoin = SKStrokeJoin.Miter;
        }
    }

    public void Dispose( ) => _paint.Dispose( );
}
