using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Text;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Interaction.Widgets;

public partial class WidgetSurface
{
    /// <summary>Focusable widgets in reading order with their list row; rows of a list contribute their focusable items.</summary>
    private (Widget Widget, int Row)[] FocusOrder( )
    {
        if ( _root is not List list )
        {
            return
            [
                .. Layout
                    .Boxes.Where( box => box.Widget.Focusable )
                    .Select( box => (box.Widget, -1) )
            ];
        }

        var order = new System.Collections.Generic.List<(Widget, int)>( );
        for ( var row = 0; row < list.Items.Length; row++ )
        {
            AddFocusable( order, list.Items[row], row );
        }

        return [.. order];
    }

    private static void AddFocusable( System.Collections.Generic.List<(Widget, int)> order, Widget widget, int row )
    {
        if ( widget.Focusable )
        {
            order.Add( (widget, row) );

            return;
        }

        foreach ( var child in widget.Children )
        {
            AddFocusable( order, child, row );
        }
    }

    /// <summary>Scrolls a list so that a row is visible. Lists of equal rows move their offset by whole rows.</summary>
    protected virtual void Reveal( List list, int row )
    {
        var offset = row < list.Offset ? row : row >= list.Offset + list.VisibleRows ? row - list.VisibleRows + 1 : list.Offset;
        Arrange( list with { Offset = offset }, Bounds );
    }

    private Outcome Navigate( KeyEvent key )
    {
        var boxes = FocusOrder( );
        if ( boxes.Length == 0 )
        {
            return Outcome.Consumed;
        }

        var index = Array.FindIndex( boxes, box => box.Widget.Id == Focus );
        if ( GridTarget( boxes, index, key ) is { } cell )
        {
            return FocusAt( boxes, cell );
        }

        var step = key.Key is KeyCode.PageUp or KeyCode.PageDown ? 4 : 1;
        if ( key.Key is KeyCode.ArrowLeft or KeyCode.ArrowUp or KeyCode.PageUp || key.Mods.HasFlag( Modifiers.Shift ) )
        {
            step = -step;
        }

        if ( key.Key is KeyCode.Tab or KeyCode.ArrowLeft or KeyCode.ArrowRight or KeyCode.ArrowUp or KeyCode.ArrowDown or KeyCode.PageUp or KeyCode.PageDown )
        {
            index = index < 0 ? step < 0 ? boxes.Length - 1 : 0 : ((index + step) % boxes.Length + boxes.Length) % boxes.Length;
        }
        else if ( key.Key is KeyCode.Home or KeyCode.End )
        {
            index = key.Key == KeyCode.Home ? 0 : boxes.Length - 1;
        }
        else
        {
            return Outcome.Ignored;
        }

        return FocusAt( boxes, index );
    }

    private Outcome FocusAt( (Widget Widget, int Row)[] boxes, int index )
    {
        if ( _root is List scrolling )
        {
            Reveal( scrolling, boxes[index].Row );
        }

        SetFocus( Layout.Find( boxes[index].Widget.Id ) );

        return Outcome.Consumed;
    }

    /// <summary>
    /// Begins typing a slider's value, unless the grip or a slider is held: the gesture keeps what it holds, so no edit is begun that nothing
    /// would own, whichever key or press asked.
    /// </summary>
    private Outcome BeginEntry( Slider slider )
    {
        if ( _gesture is MovingGrip or DraggingSlider )
        {
            return Outcome.Consumed;
        }

        Gesture( WidgetGestureEvent.BeganEntry( slider, BeginEdit( slider.Property ) ) );
        KeyboardFocusVersion++;

        return Outcome.With( new EnableTextInput( EntryBounds( ) ) );
    }

    /// <summary>
    /// Where the value is typed: in place in a stacked or inline slider's value field, the label and track staying visible beside it;
    /// for a compact slider, in the field of its typing box.
    /// </summary>
    private Rect2? EntryBounds( )
    {
        if ( Entry is not { } entry || Layout.Find( entry ) is not { Widget: Slider slider } box )
        {
            return null;
        }

        return EntryBox( ) is { } popup ? new( popup.Left + 12, popup.Top + 36, popup.Right - 12, popup.Top + 66 ) : slider.EntryIn( box.Bounds );
    }

    /// <summary>A press inside the typing box keeps typing; anywhere else finishes it.</summary>
    private Outcome EntryPress( Point2 point ) => EntryBox( ) is { } typing && typing.Contains( point ) ? Outcome.Consumed : FinishEntry( outside: true );

    /// <summary>A compact slider's typing box, as Wayscriber's: 180 by 96 under its value chip, or above it with no room below.</summary>
    private Rect2? EntryBox( )
    {
        if ( Entry is not { } entry || Layout.Find( entry ) is not { Widget: Slider { Compact: true } slider } box )
        {
            return null;
        }

        var chip = slider.EntryIn( box.Bounds );
        var viewport = _app.Viewport.Size;
        var x = Math.Clamp( chip.Center.X - 90, 8, MathF.Max( 8, viewport.Width - 188 ) );
        var y = chip.Bottom + 104 <= viewport.Height ? chip.Bottom + 8 : MathF.Max( 0, chip.Top - 104 );

        return new( x, y, x + 180, y + 96 );
    }

    private Outcome EntryText( TextCommit commit )
    {
        if ( _gesture is not TypingValue typing )
        {
            return Outcome.Ignored;
        }

        Gesture( WidgetGestureEvent.Typed( FilterEntry( TextEdit.RemoveTail( typing.Buffer, commit.DeleteBefore ) + commit.Text ) ) );

        return Outcome.Consumed;
    }

    private Outcome EntryKey( KeyEvent key )
    {
        if ( key.Key == KeyCode.Escape )
        {
            return Cancel( )
                .Combine( Outcome.With( new EnableTextInput( null ) ) );
        }

        if ( key.Key == KeyCode.Enter )
        {
            return FinishEntry( outside: false );
        }

        var buffer = (_gesture as TypingValue)?.Buffer ?? "";
        if ( key.Key == KeyCode.Backspace )
        {
            Gesture( WidgetGestureEvent.Typed( buffer[..Math.Max( 0, buffer.Length - 1 )] ) );
        }
        else if ( key.Mods is Modifiers.None or Modifiers.Shift )
        {
            Gesture( WidgetGestureEvent.Typed( FilterEntry( buffer + key.Text ) ) );
        }

        return Outcome.Consumed;
    }

    private static string FilterEntry( string value )
    {
        var result = new System.Text.StringBuilder( 6 );
        var dot = false;
        foreach ( var character in value )
        {
            if ( result.Length == 6 )
            {
                break;
            }

            if ( result.Length == 0 && character is '-' or '−' )
            {
                result.Append( '-' );

                continue;
            }

            if ( char.IsAsciiDigit( character ) || character == '.' && !dot )
            {
                result.Append( character );
                dot |= character == '.';
            }
        }

        return result.ToString( );
    }

    private Outcome FinishEntry( bool outside )
    {
        var typing = _gesture as TypingValue;
        var buffer = typing?.Buffer ?? "";
        if ( typing is null || !float.TryParse( buffer, NumberStyles.Float, CultureInfo.InvariantCulture, out var typed ) )
        {
            if ( outside || buffer.Length == 0 )
            {
                return Cancel( )
                    .Combine( Outcome.With( new EnableTextInput( null ) ) );
            }

            _app.Tell( _app.UiText.Feedback.EnterNumber );

            return Outcome.Consumed;
        }

        var slider = typing.Typed;
        var value = Math.Clamp( typed / slider.DisplayScale, slider.Minimum, slider.Maximum );
        if ( slider.Property == DomainTokens.DrawingPropertyNames.Sides )
        {
            value = MathF.Round( value / slider.Snap ) * slider.Snap;
        }

        typing.Edit?.Preview( slider.Property, new PropertyValue.Number( value ) );
        var result = typing.Edit?.Commit( ) ?? Outcome.Consumed;
        Gesture( WidgetGestureEvent.Finished );
        KeyboardFocusVersion++;

        return result.Combine( Outcome.With( new EnableTextInput( null ) ) );
    }

    /// <summary>Where the pointer activated a widget, while <see cref="Activate"/> runs; null when the keyboard did.</summary>
    protected Point2? ActivationPoint { get; private set; }

    protected virtual Outcome Activate( Widget widget ) => widget switch
    {
        Button button => _app.ActivateToolbar( button.Command ),
        Toggle toggle => _app.ActivateToolbar( toggle.Command ),
        Swatch swatch => ApplySwatch( swatch.Color ),
        _ => Outcome.Consumed
    };

    protected virtual Outcome ApplySwatch( Rgba color, bool fill = false ) => fill ? _app.ApplyFill( color ) : _app.PreviewColor( color );

    private Outcome Cancel( )
    {
        KeyboardFocusVersion++;
        _keyboardFocus = false;
        var held = _gesture;
        held.Edit?.Cancel( );
        Gesture( WidgetGestureEvent.Canceled );
        if ( held is MovingGrip grip )
        {
            Layout.Translate( new( grip.StartBounds.Left - Bounds.Left, grip.StartBounds.Top - Bounds.Top ) );
            Bounds = grip.StartBounds;
            _app.RestoreToolbarPosition( grip.Start );
        }

        _tooltip.Click( );

        return held is TypingValue ? Outcome.With( new EnableTextInput( null ) ) : Outcome.Consumed;
    }

    private Outcome Tick( long now )
    {
        _tooltip.Tick( now );

        return Outcome.Ignored;
    }

    /// <summary>The largest scroll offset of a list root; lists of equal rows stop when their last row is visible.</summary>
    protected virtual int LastScrollOffset( List list ) => Math.Max( 0, list.Items.Length - list.VisibleRows );

    /// <summary>After an input or a command: an entry a rebuild lost gives its edit back. One that overrides this does at its next input.</summary>
    public virtual void Reflow( ) => GiveBackLostEntry( );

    public virtual void Closed( )
    {
    }

    public virtual void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        if ( Bounds.IsEmpty )
        {
            return;
        }

        Layout.Build( builder, Id.Value, PaintLayer, _keyboardFocus ? Focus : null, _gesture.Pressed, _app.UiText, _hover,
            _gesture.Slider?.Id, _gesture.Raw, PaintedColor, Bounds, Opacity, PaintedFill, PaintedBackground );

        if ( FooterText is { } footer )
        {
            var footerBounds = new Rect2( Bounds.Left, Bounds.Bottom - FooterHeight, Bounds.Right, Bounds.Bottom );
            if ( _footerNode is null || _footerNode.Bounds != footerBounds || _footerNode.Payload is not WidgetVisual { Label: var label } || label != footer )
            {
                _footerNode = new( new( PaintLayer, Id.Value + LocalNames.Footer, 0 ), footerBounds, NodeSpace.Screen,
                    new WidgetVisual( WidgetKinds.Hint, footer ) );
            }

            builder.Add( _footerNode );
        }

        if ( _root is List list )
        {
            var content = ContentBounds( Bounds );
            var scrollBounds = new Rect2( Bounds.Left, content.Top, Bounds.Right, Bounds.Bottom - FooterHeight );
            ScrollIndicator.Build( builder, Id.Value, scrollBounds, list.Offset, list.VisibleRows, list.Items.Length,
                LastScrollOffset( list ) );
        }

        if ( EntryBox( ) is { } typing && _gesture is TypingValue { Typed: var compact } entering )
        {
            builder.Add( new( new( NodeLayer.Overlay, Id.Value + LocalNames.Entry, 0 ), typing, NodeSpace.Screen,
                new ValueEntryVisual( compact.Label ?? "", entering.Buffer, compact.Digits, _app.UiText.Paint.UnitCaption( compact.Unit ) )
                { Hint = _app.UiText.Paint.EntryHint } ) );
        }
        else if ( EntryBounds( ) is { } entry && _gesture is TypingValue { Typed: var slider } entered )
        {
            // Until a digit is typed the field shows the current value, dimmed: typing replaces it.
            builder.Add( new( new( NodeLayer.Overlay, Id.Value + LocalNames.Entry, 0 ), entry, NodeSpace.Screen,
                new WidgetVisual( WidgetKinds.ValueField, entered.Buffer, Focused: true ) { Detail = slider.Readout( _app.UiText.Paint ) } ) );
        }

        if ( !SuppressTooltips && _tooltip.Visible is { } tooltip )
        {
            var anchor = _tooltip.Owner is { } owner ? TooltipAnchor( owner ) : Bounds;
            var bounds = Popover.Anchor( anchor, TooltipSize( tooltip ), SurfaceCoordinates.Scale( layout.Viewport, 1 / CoordinateScale ) );
            builder.Add( new( new( NodeLayer.Overlay, Id.Value + LocalNames.Tooltip, 0 ), bounds, NodeSpace.Screen,
                new WidgetVisual( WidgetKinds.Tooltip, tooltip ) ) );
        }
    }

    /// <summary>A lost entry asks for a tick at once, so its edit is given back however the surface lays out.</summary>
    public virtual long? NextDeadline( long now ) => _gesture is LostEntry ? now : _tooltip.NextDeadline;
}

file static class LocalNames
{
    internal const string Entry = ":entry";

    internal const string Footer = ":footer";

    internal const string Tooltip = ":tooltip";
}
