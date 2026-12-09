using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Find;
using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Pickers;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Replay;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Text;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

internal sealed partial class ChromePainter
{
    private void ButtonPlate( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        _paint.Color = widget.Pressed ? PressedPlate :
            widget.Checked == true ? CheckedPlate :
            widget is { Hovered: true } or { Kind: WidgetKinds.ActionButton } ? Hover : Panel;

        if ( ButtonPlateRule.HasPlate( widget ) )
        {
            var plate = bounds;
            plate.Inflate( -3, -3 );
            canvas.DrawRoundRect( plate, 5, 5, _paint );
        }
    }

    internal void Paint( SKCanvas canvas, DisplayNode node )
    {
        _context.Language = node.Language;
        var bounds = RenderPrimitives.Rect( node.DrawingBounds );
        _context.ResetPaint( _paint );
        if ( TryPaintFeedback( canvas, node.Payload ) )
        {
            return;
        }

        switch ( node.Payload )
        {
            case FindHighlightVisual highlight:
                _find.Highlight( canvas, bounds, highlight );

                break;
            case InlineTextFieldVisual field:
                _find.Field( canvas, bounds, field );

                break;
            case ReviewVisual review:
                _review.Paint( canvas, bounds, review );

                break;
            case ScrollVisual scroll:
                Scroll( canvas, bounds, scroll );

                break;
            case WidgetVisual widget:
                Widget( canvas, bounds, widget );

                break;
            case VeilVisual veil:
                _paint.Color = new SKColor( 0, 0, 0, veil.Alpha );
                canvas.DrawRoundRect( bounds, veil.Radius, veil.Radius, _paint );

                break;
            case StatusVisual status:
                _status.Paint( canvas, bounds, status );

                break;
            case ColorPickerVisual picker:
                Picker( canvas, bounds, picker );

                break;
            case ValueEntryVisual entry:
                ValueEntry( canvas, bounds, entry );

                break;
            case PenFeelVisual feel:
                PenFeel( canvas, feel );

                break;
            case TourCardVisual tour:
                _tour.Paint( canvas, tour );

                break;
            case RadialMenuVisual radial:
                _radial.Paint( canvas, radial );

                break;
            case PresentationVisual presentation:
                _presentation.Paint( canvas, bounds, presentation );

                break;
            case EraserBrushVisual brush:
                _presentation.EraserBrush( canvas, brush );

                break;
            case ChipVisual chip:
                _chipLayer.Color = SKColors.White.WithAlpha( ( byte ) MathF.Round( chip.Opacity * 255 ) );
                canvas.SaveLayer( bounds, _chipLayer );
                canvas.DrawRoundRect( bounds, 11, 11, _paint );
                _context.Label( canvas, _paint, chip.Label, bounds, Ink, chip.FontSize );
                canvas.Restore( );

                break;
            case GuideVisual or TimerVisual or ReplayTimelineVisual or ReplayFadeVisual:
                TimerOrGuide( canvas, bounds, node.Payload );

                break;
            case string caption:
                canvas.DrawRoundRect( bounds, 7, 7, _paint );
                _context.Label( canvas, _paint, caption, bounds, Ink );

                break;
            case ScreenRegionVisual region:
                _regions.Paint( canvas, bounds, region );

                break;
            case SizeBadgeVisual badge:
                _regions.SizeBadge( canvas, bounds, badge.Text );

                break;
            case ToolPreviewVisual preview:
                _toolPreview.Paint( canvas, bounds, preview );

                break;
            case TextScanVisual scan:
                _regions.TextScan( canvas, bounds, scan );

                break;
            case ThrustersVisual thrusters:
                _thrusters.Paint( canvas, thrusters );

                break;
            default:
                throw new ArgumentException( "Unsupported chrome payload." );
        }
    }

    /// <summary>Paints pointer feedback and what marks shapes and text being edited.</summary>
    /// <returns>Whether the payload was one of them.</returns>
    private bool TryPaintFeedback( SKCanvas canvas, object payload )
    {
        switch ( payload )
        {
            case LongPressVisual ring:
                LongPressPainter.Paint( canvas, _context, _paint, ring );

                return true;
            case SelectionFrameVisual selection:
                SelectionFrame( canvas, selection );

                return true;
            case CopyFlashVisual flash:
                CopyFlashPainter.Paint( canvas, _paint, Accent, flash );

                return true;
            case TextSelectionVisual selection:
                TextSelection( canvas, selection );

                return true;
            case TextCaretVisual caret:
                TextCaret( canvas, caret );

                return true;
            case TextFrameVisual frame:
                TextFrame( canvas, frame );

                return true;
            default:
                return false;
        }
    }

    private void SelectionFrame( SKCanvas canvas, SelectionFrameVisual selection )
    {
        _paint.Style = SKPaintStyle.Stroke;
        _paint.Color = Accent;
        _paint.StrokeWidth = 1;
        for ( var index = 0; index < 4; index++ )
        {
            var start = selection.Corner( index );
            var end = selection.Corner( (index + 1) % 4 );
            canvas.DrawLine( start.X, start.Y, end.X, end.Y, _paint );
        }

        if ( selection.RotateHandle is { } handle )
        {
            var top = new Point2( (selection.TopLeft.X + selection.TopRight.X) / 2, (selection.TopLeft.Y + selection.TopRight.Y) / 2 );
            canvas.DrawLine( top.X, top.Y, handle.X, handle.Y, _paint );
        }
    }

    private void Scroll( SKCanvas canvas, SKRect bounds, ScrollVisual scroll )
    {
        _paint.Color = _context.Palette.ScrollTrack;
        canvas.DrawRoundRect( bounds, 2, 2, _paint );
        var height = MathF.Min( bounds.Height, MathF.Max( 12, bounds.Height * scroll.Visible / Math.Max( 1, scroll.Total ) ) );
        var top = bounds.Top + (bounds.Height - height) * scroll.Offset / Math.Max( 1, scroll.LastOffset );
        _paint.Color = _context.Palette.ScrollThumb;
        canvas.DrawRoundRect( new SKRect( bounds.Left, top, bounds.Right, top + height ), 2, 2, _paint );
    }

    private void TextFrame( SKCanvas canvas, TextFrameVisual frame )
    {
        using var scope = new CanvasScope( canvas );
        var t = frame.Transform;
        canvas.Concat( new SKMatrix( t.M11, t.M21, t.Dx, t.M12, t.M22, t.Dy,
            0, 0, 1 ) );

        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 1.25f;
        _paint.Color = Accent.WithAlpha( 190 );
        _paint.PathEffect = FrameDash;
        canvas.DrawRoundRect( RenderPrimitives.Rect( frame.Box ), 4, 4, _paint );
        _paint.PathEffect = null;
        _paint.Style = SKPaintStyle.Fill;
    }

    private void TextSelection( SKCanvas canvas, TextSelectionVisual selection )
    {
        using var scope = new CanvasScope( canvas );
        var t = selection.Transform;
        canvas.Concat( new SKMatrix( t.M11, t.M21, t.Dx, t.M12, t.M22, t.Dy,
            0, 0, 1 ) );

        _paint.Color = selection.Underline ? Accent : new SKColor( 64, 156, 255, 95 );
        _paint.Style = SKPaintStyle.Fill;
        foreach ( var rect in selection.Rectangles )
        {
            canvas.DrawRect( RenderPrimitives.Rect( selection.Underline ? new( rect.Left, rect.Bottom - 1, rect.Right, rect.Bottom ) : rect ), _paint );
        }
    }

    private void TextCaret( SKCanvas canvas, TextCaretVisual caret )
    {
        using var canvasScope = new CanvasScope( canvas );
        var t = caret.Transform;
        canvas.Concat( new SKMatrix( t.M11, t.M21, t.Dx, t.M12, t.M22, t.Dy,
            0, 0, 1 ) );

        // The caret and preedit take the text's colour as shown, so they stay visible when a profile changes it.
        _paint.Color = RenderPrimitives.Color( Colors.Text( caret.Style.Stroke, caret.TextStyle.Background, Shown, caret.Style.Opacity ), caret.Style.Opacity );
        if ( caret.Preedit.Length > 0 )
        {
            var layout = _context.TextEngine.Layout( caret.Preedit, caret.TextStyle, null );
            _context.TextEngine.Draw( canvas, caret.Preedit, caret.TextStyle, null, caret.Position, _paint );
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 1;
            canvas.DrawLine( caret.Position.X, caret.Position.Y + layout.Size.Height - 1, caret.Position.X + layout.Size.Width,
                caret.Position.Y + layout.Size.Height - 1, _paint );
        }

        if ( caret.Visible )
        {
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = MathF.Max( 1.5f, caret.TextStyle.Size * .06f );
            canvas.DrawLine( caret.Position.X, caret.Position.Y, caret.Position.X, caret.Position.Y + caret.Height, _paint );
        }

        canvas.Restore( );
    }
}

/// <summary>
/// A button shows its plate while pressed, checked or hovered. A text field always has one, and so does an action button that can act:
/// one that cannot, such as the zoom pill's Reset at 100%, keeps only its muted label, as a greyed button does.
/// </summary>
file static class ButtonPlateRule
{
    internal static bool HasPlate( WidgetVisual widget )
    {
        if ( widget.Pressed || widget.Checked == true || widget.Hovered )
        {
            return true;
        }

        return widget.Kind == WidgetKinds.TextField || widget is { Kind: WidgetKinds.ActionButton, Enabled: true };
    }
}
