using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Text;

internal sealed partial class TextSurface
{
    /// <summary>How far apart two presses may land, and how far a press may travel, for them to count as clicks in a row, in pixels.</summary>
    private const float ClickPixels = 6;

    /// <summary>How soon a press must follow the last one to count as the next click in a row.</summary>
    private static readonly TimeSpan ClickTime = TimeSpan.FromMilliseconds( 400 );

    /// <summary>How many clicks a row counts before it starts again: a word, then a paragraph.</summary>
    private const int ClicksInARow = 3;

    private TextDrag _drag = TextDrag.None;

    /// <summary>The clicks in a row on the text: a second selects a word, a third its paragraph, and a fourth starts again.</summary>
    private readonly ClickSequence _clicks = new( ClickTime, ClickPixels );

    private (TextLayout Layout, Affine2 Transform, TextStyle Style) Geometry => TextEditorLayout.TextKindData( Snapshot, State.ShapeContext );

    private Rect2 WrapBounds
    {
        get
        {
            var data = TextEditorLayout.TextKindData( PaintSnapshot, State.ShapeContext );
            var edge = MathF.Max( 40, data.Layout.Size.Width ) + CardPadding( data.Style );
            var point = State.Viewport.ToScreen( data.Transform.Transform( new Point2( edge + 14 / State.Viewport.Zoom, data.Layout.Size.Height / 2 ) ) );
            var x = Math.Clamp( point.X, 8, MathF.Max( 8, State.Viewport.Size.Width - 8 ) );
            var y = Math.Clamp( point.Y, 8, MathF.Max( 8, State.Viewport.Size.Height - 8 ) );

            return new( x - 6, y - 10, x + 6, y + 10 );
        }
    }

    private static float CardPadding( TextStyle style ) => style.Background is null ? 0 : TextBackdrop.Padding( style );

    private Point2 Local( Point2 screen ) => Geometry.Transform.TryInverse( out var inverse ) ? inverse.Transform( State.Viewport.ToScene( screen ) ) : default;

    private Outcome Pointer( PointerButton button )
    {
        if ( !button.Pressed )
        {
            return StopPointer( );
        }

        if ( !Contains( button.Position ) )
        {
            if ( !IsExisting && Text.Length == 0 )
            {
                _draft = _draft with { Placement = _draft.Placement with { Origin = PlaceAt( State.Viewport.ToScene( button.Position ) ) } };
                Preview( );

                return Outcome.Consumed;
            }

            var finished = _app.FinishText( true, false );

            return IsExisting && State.Session.Tools.CurrentTool != Tool.Text
                ? finished
                : finished.Combine( _app.BeginText( State.Viewport.ToScene( button.Position ) ) );
        }

        var count = _clicks.Press( button.Position, button.Timestamp, State.Clock, ClicksInARow );
        if ( WrapBounds.Contains( button.Position ) )
        {
            if ( count == 2 )
            {
                _draft = TextKind.WithWrapWidth( Snapshot, null, State.ShapeContext );
                Preview( );
            }
            else
            {
                Drag( new( TextDrag.Wrapping ) );
            }

            return Outcome.Consumed;
        }

        if ( button.Mods.HasFlag( Modifiers.Alt ) )
        {
            Drag( new( new MovingText( State.Viewport.ToScene( button.Position ), Snapshot.Placement.Origin ) ) );

            return Outcome.Consumed;
        }

        var localPoint = Local( button.Position );
        _preedit = "";
        var position = HitPosition( localPoint );
        var index = position.Stop.Offset;
        if ( count == 2 )
        {
            _editor.SelectWord( index );
        }
        else if ( count == 3 )
        {
            _editor.SelectParagraph( index );
        }
        else
        {
            _editor.Move( index, button.Mods.HasFlag( Modifiers.Shift ) );
        }

        _editor.VisualHint = new( position.Line, position.Alternative );
        Drag( new( TextDrag.Selecting ) );
        _preferredX = null;
        Changed( );

        return Outcome.Consumed;
    }

    private Outcome Motion( PointerMoved motion )
    {
        // A press that leaves the click radius is a drag, a moved box, a wrap or a selection, so the next press counts clicks afresh, even
        // back where it began.
        if ( IsPointerHeld )
        {
            _clicks.Moved( motion.Position );
        }

        if ( _drag == TextDrag.Wrapping )
        {
            var local = Local( motion.Position );
            var right = Local( new( State.Viewport.Size.Width - 4, motion.Position.Y ) ).X;

            var minimum = MathF.Max( 40, Geometry.Style.Size * 2 );
            var padding = CardPadding( Geometry.Style );
            _draft = TextKind.WithWrapWidth( Snapshot, Math.Clamp( local.X - padding, minimum, MathF.Max( minimum, right - padding ) ), State.ShapeContext );
            Preview( );

            return Outcome.Consumed;
        }

        if ( _drag is MovingText moving )
        {
            var origin = moving.Origin + (State.Viewport.ToScene( motion.Position ) - moving.Start);
            _draft = Snapshot with { Placement = Snapshot.Placement with { Origin = origin } };
            Preview( );

            return Outcome.Consumed;
        }

        if ( _drag != TextDrag.Selecting )
        {
            return Outcome.Ignored;
        }

        var point = Local( motion.Position );
        var position = HitPosition( point );
        _preedit = "";
        _editor.Move( position.Stop.Offset, extend: true );
        _editor.VisualHint = new( position.Line, position.Alternative );
        Changed( );

        return Outcome.Consumed;
    }

    private bool IsPointerHeld => _drag.Held;

    /// <summary>The only writer of <see cref="_drag"/>.</summary>
    private void Drag( TextDragEvent change ) => _drag = _drag.After( change );

    private Outcome StopPointer( )
    {
        Drag( TextDragEvent.End );

        return Outcome.Consumed;
    }

    private void ClampDraft( ) => _draft = Clamped( _draft );

    private Shape Clamped( Shape draft )
    {
        var viewport = State.Viewport;
        var allowed = new Rect2( 4, 4, MathF.Max( 4, viewport.Size.Width - 4 ), MathF.Max( 4, State.VisibleCanvasBottom - 4 ) );
        if ( _original is not null )
        {
            allowed = allowed.Union( viewport.ToScreen( State.Kinds.WorldBounds( _original, State.ShapeContext ) ) );
        }

        var bounds = viewport.ToScreen( State.Kinds.WorldBounds( draft, State.ShapeContext ) );
        var x = bounds.Width <= allowed.Width ? Math.Clamp( 0, allowed.Left - bounds.Left, allowed.Right - bounds.Right ) : allowed.Left - bounds.Left;
        var y = bounds.Height <= allowed.Height ? Math.Clamp( 0, allowed.Top - bounds.Top, allowed.Bottom - bounds.Bottom ) : allowed.Top - bounds.Top;

        return x == 0 && y == 0
            ? draft
            : draft with { Placement = draft.Placement with { Origin = draft.Placement.Origin + new Vector2( x / viewport.Zoom, y / viewport.Zoom ) } };
    }
}
