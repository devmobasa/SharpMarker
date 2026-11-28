using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using DomainTokens = global::SharpMarker.Domain;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Widgets;

public partial class WidgetSurface
{
    public void Dodged( Vector2 shift ) => Shift = shift;

    /// <summary>Where a box of the surface shows, which is where a popup anchored to it opens.</summary>
    protected Rect2 Shown( Rect2 bounds ) => SurfaceCoordinates.Scale( bounds, CoordinateScale ).Translate( Shift );

    /// <summary>What a slider here changes: the style of the selection or the next drawing, unless a panel edits something else.</summary>
    protected virtual IPropertyEdit? BeginEdit( string property ) => _app.BeginStyleEdit( property );

    /// <summary>The part of the surface its widgets are arranged in; the rest holds a header, footer or scrollbar gutter.</summary>
    protected virtual Rect2 ContentBounds( Rect2 bounds ) =>
        new( bounds.Left, bounds.Top, bounds.Right, MathF.Max( bounds.Top, bounds.Bottom - FooterHeight ) );

    public void Arrange( Widget root, Rect2 bounds )
    {
        _root = root;
        Bounds = bounds;
        Layout.Arrange( root, ContentBounds( bounds ) );

        // A rebuild that lays out no slider for a typed value, as a reload or a daemon action that changes the tool can, ends the entry:
        // nothing would show what is typed, yet the surface would keep the keys and every press. The toolbar is rebuilt as a frame is built,
        // so its edit is given back at the next input or settle, where a cancel cannot change what that frame drew.
        if ( _gesture is TypingValue typing && Layout.Find( typing.Typed.Id ) is null )
        {
            Gesture( WidgetGestureEvent.SliderLost );
        }

        if ( Focus is not null && Layout.Find( Focus ) is null )
        {
            KeyboardFocusVersion++;
            Focus = null;
            _keyboardFocus = false;
            _tooltip.Click( );
        }
    }

    public virtual bool Contains( Point2 point ) => Bounds.Contains( point );

    public virtual Claim ClaimPointer( Point2 point, MouseButton? button ) =>
        Entry is not null ? Claim.Consume : Contains( point ) ? button == MouseButton.Left ? Claim.Capture : Claim.Consume : Claim.None;

    public void FocusFirst( )
    {
        KeyboardFocusVersion++;
        SetFocus( Layout.Boxes.FirstOrDefault( box => box.Widget.Focusable ) );
    }

    internal void ReleaseKeyboardFocus( )
    {
        if ( _keyboardFocus )
        {
            _keyboardFocus = false;
            Focus = null;
            KeyboardFocusVersion++;
            _tooltip.Click( );
        }
    }

    private void SetFocus( WidgetBox? box )
    {
        Focus = box?.Widget.Id;
        _keyboardFocus = Focus is not null;
        _tooltip.Hover( Focus, box is null ? null : TooltipText( box.Widget ), true );
    }

    /// <summary>The control a tooltip owner names: a widget's box, or a compact slider's value chip.</summary>
    protected Rect2? OwnerBounds( string owner ) => owner.EndsWith( ValueSuffix, StringComparison.Ordinal ) &&
                                                    Layout.Find( owner[..^ValueSuffix.Length] ) is { Widget: Slider slider } chip
        ? slider.EntryIn( chip.Bounds )
        : Layout.Find( owner )?.Bounds;

    /// <summary>The tooltip a widget shows after hovering or keyboard focus; null shows none.</summary>
    protected virtual string? TooltipText( Widget widget ) => widget.Hint ?? widget.Label;

    /// <summary>The rectangle a tooltip is placed below (or above, when there is no room).</summary>
    protected virtual Rect2 TooltipAnchor( string owner ) => Bounds;

    protected virtual Size2 TooltipSize( string text ) => new( 300, 28 );

    public virtual Outcome Handle( InputEvent input )
    {
        GiveBackLostEntry( );

        return input switch
        {
            PointerButton button => ButtonEvent( button ),
            PointerMoved motion => Motion( motion ),
            PointerLeft => Leave( ),
            Scrolled scroll => Wheel( scroll ),
            KeyEvent { Pressed: true } key => Key( key ),
            TextCommit commit => EntryText( commit ),
            InteractionCanceled { Reason: TokenNames.OutsidePress } when Entry is not null => FinishEntry( outside: true ),
            InteractionCanceled => Cancel( ),
            FocusChanged { Gained: false } => Cancel( ),
            Tick tick => Tick( tick.Timestamp ),
            _ => Outcome.Ignored
        };
    }

    /// <summary>An entry a rebuild lost gives its edit back, outside the frame build that lost it.</summary>
    private void GiveBackLostEntry( )
    {
        if ( _gesture is LostEntry lost )
        {
            lost.Edit?.Cancel( );
            Gesture( WidgetGestureEvent.Canceled );
        }
    }

    private Outcome ButtonEvent( PointerButton button )
    {
        if ( button.Button != MouseButton.Left )
        {
            if ( button is { Pressed: true, Button: MouseButton.Right } &&
                 !HoldsGesture &&
                 Layout.Hit( button.Position ) is { } secondary )
            {
                _tooltip.Click( );

                return SecondaryPress( secondary );
            }

            return Outcome.Consumed;
        }

        _tooltip.Click( );
        if ( !button.Pressed )
        {
            return Release( button );
        }

        if ( Entry is not null )
        {
            return EntryPress( button.Position );
        }

        // One contact holds a gesture: the seat lets no other device press while the grip or a slider is held, and a left press that came
        // anyway leaves what is held, and its edit, as they are.
        if ( _gesture is MovingGrip or DraggingSlider )
        {
            return Outcome.Consumed;
        }

        var box = Layout.Hit( button.Position );
        if ( box is null )
        {
            return Outcome.Consumed;
        }

        // Ctrl+Shift+click on a command asks for its new shortcut on release, as in Wayscriber, even while the command is unavailable.
        if ( RebindsShortcuts && button.Mods == (Modifiers.Ctrl | Modifiers.Shift) && ShortcutCommand( box.Widget ) is not null )
        {
            Gesture( WidgetGestureEvent.Pressed( box.Widget.Id, rebind: true ) );

            return Outcome.Consumed;
        }

        if ( !box.Widget.Enabled )
        {
            Gesture( WidgetGestureEvent.PressedDisabled );
            _app.Tell( box.Widget.Hint ?? _app.UiText.Feedback.ItemUnavailable );

            return Outcome.Consumed;
        }

        KeyboardFocusVersion++;
        Focus = box.Widget.Id;
        _keyboardFocus = false;
        if ( Focus == TokenNames.Grip )
        {
            if ( _app.Toolbar.Pinned )
            {
                Gesture( WidgetGestureEvent.Pressed( Focus ) );
                _app.Tell( _app.UiText.Toolbar.UnpinToMoveTheToolbar );
            }
            else
            {
                Gesture( WidgetGestureEvent.GrabbedGrip( button.Position, _app.Toolbar, Bounds ) );
            }

            return Outcome.Consumed;
        }

        if ( box.Widget is Slider slider )
        {
            return PressSlider( slider, box.Bounds, button.Position );
        }

        Gesture( WidgetGestureEvent.Pressed( Focus ) );

        return Outcome.Consumed;
    }

    /// <summary>
    /// A press on a slider: a level control takes the level pressed, the value field begins typing, the label column only focuses the row,
    /// and the track takes hold of the knob, without jumping it when the press lands within nine pixels of it.
    /// </summary>
    private Outcome PressSlider( Slider slider, Rect2 bounds, Point2 point )
    {
        if ( slider.Presentation != SliderPresentation.Track )
        {
            Gesture( WidgetGestureEvent.Pressed( slider.Id ) );

            return PressLevel( slider, bounds, point );
        }

        if ( slider.HitsValue( bounds, point ) )
        {
            return BeginEntry( slider );
        }

        var track = slider.TrackIn( bounds );
        if ( slider.Inline && point.X < track.Left - 9 )
        {
            // The label column only focuses the row; it never jumps the value to its minimum.
            Gesture( WidgetGestureEvent.Pressed( slider.Id ) );

            return Outcome.Consumed;
        }

        var edit = BeginEdit( slider.Property );
        var knob = track.Left + slider.Fraction( slider.Value ) * MathF.Max( 1, track.Width );
        var offset = MathF.Abs( point.X - knob ) <= 9 ? point.X - knob : 0;
        Gesture( WidgetGestureEvent.GrabbedSlider( slider, edit, offset ) );

        return Adjust( point );
    }

    /// <summary>A secondary action keeps value entry in charge and dismisses the old tooltip before opening another surface.</summary>
    protected virtual Outcome SecondaryPress( WidgetBox box )
    {
        if ( box.Widget is Swatch swatch &&
             swatch.Id.StartsWith( LocalNames.Swatch, StringComparison.Ordinal ) &&
             int.TryParse( swatch.Id.AsSpan( LocalNames.Swatch.Length ), out var index ) )
        {
            return _app.RecolorSwatch( index, Shown( box.Bounds ) );
        }

        return Outcome.Consumed;
    }

    private Outcome Release( PointerButton button )
    {
        var held = _gesture;
        if ( held is DraggingSlider { Edit: { } edit } )
        {
            Adjust( button.Position );
            var result = edit.Commit( );
            Gesture( WidgetGestureEvent.Released );

            return result;
        }

        Gesture( WidgetGestureEvent.Released );
        if ( held is MovingGrip )
        {
            GripReleased( );

            return Outcome.With( new SaveToolbar( _app.Toolbar ) );
        }

        if ( held is TypingValue )
        {
            return Outcome.Consumed;
        }

        var released = Layout.Hit( button.Position );
        if ( released is null || released.Widget.Id != held.Pressed )
        {
            return Outcome.Consumed;
        }

        if ( held is PressingWidget { Rebind: true } && ShortcutCommand( released.Widget ) is { } command )
        {
            return _app.EditShortcut( command );
        }

        // Shift+click on a quick colour fills with it, where this surface offers a fill.
        if ( released.Widget is Swatch swatch && button.Mods == Modifiers.Shift && Layout.Find( WidgetIds.Fill ) is not null )
        {
            return ApplySwatch( swatch.Color, fill: true );
        }

        ActivationPoint = button.Position;
        var outcome = Activate( released.Widget );
        ActivationPoint = null;

        return outcome;
    }

    /// <summary>The command a button or row runs, when it is one with shortcuts; toolbar controls such as Pin or More have none.</summary>
    private string? ShortcutCommand( Widget widget ) => widget switch
    {
        Button button => button.Command,
        Toggle toggle => toggle.Command,
        _ => null
    } is { } name &&
                                                        _app.Commands.All.Any( command => command.Name == name )
        ? name
        : null;

    /// <summary>Called when a grip drag ends, before its position is saved.</summary>
    protected virtual void GripReleased( )
    {
    }

    private Outcome Motion( PointerMoved motion )
    {
        if ( _gesture is MovingGrip grip )
        {
            var requested = motion.Position - grip.Last;
            var delta = new Vector2( Math.Clamp( Bounds.Left + requested.X, 0, LayoutSize.Width - Bounds.Width ) - Bounds.Left,
                Math.Clamp( Bounds.Top + requested.Y, 0, LayoutSize.Height - Bounds.Height ) - Bounds.Top );

            var extent = new Rect2( Bounds.Left, Bounds.Top, Bounds.Left + DragExtent.Width, Bounds.Top + DragExtent.Height );
            var outcome = _app.MoveToolbar( delta * CoordinateScale, SurfaceCoordinates.Scale( extent, CoordinateScale ) );
            Bounds = new( Bounds.Left + delta.X, Bounds.Top + delta.Y, Bounds.Right + delta.X, Bounds.Bottom + delta.Y );
            Layout.Translate( delta );
            Gesture( WidgetGestureEvent.Moved( motion.Position ) );

            return outcome;
        }

        // Only a held press drags a slider; while its value is typed, the pointer hovers as it does when nothing is held.
        if ( _gesture is DraggingSlider )
        {
            return Adjust( motion.Position );
        }

        var box = Layout.Hit( motion.Position );
        _hover = box?.Widget.Id;
        if ( box?.Widget is Slider { ValueHint: { } valueHint } chipped && chipped.HitsValue( box.Bounds, motion.Position ) )
        {
            // The value chip has its own tooltip, placed under the chip.
            _tooltip.Hover( chipped.Id + ValueSuffix, valueHint );

            return Outcome.Consumed;
        }

        _tooltip.Hover( box?.Widget.Id, box is null ? null : TooltipText( box.Widget ) );

        return Outcome.Consumed;
    }

    private Outcome Leave( )
    {
        _hover = null;
        _tooltip.Hover( null, null );

        return Outcome.Ignored;
    }

    private Outcome Adjust( Point2 point )
    {
        if ( _gesture is not DraggingSlider { Edit: { } edit } drag || Layout.Find( drag.Dragged.Id ) is not { } box )
        {
            return Outcome.Consumed;
        }

        var slider = drag.Dragged;
        var track = slider.TrackIn( box.Bounds );
        var fraction = (point.X - drag.KnobOffset - track.Left) / MathF.Max( 1, track.Width );
        Gesture( WidgetGestureEvent.Adjusted( Math.Clamp( fraction, 0, 1 ) ) );
        edit.Preview( slider.Property, new PropertyValue.Number( slider.At( fraction ) ) );

        return Outcome.Consumed;
    }

    public virtual string Cursor( Point2 point )
    {
        var widget = Layout.Hit( point )?.Widget;

        return widget?.Id == TokenNames.Grip ? "move" : Entry is not null ? "text" : "default";
    }

    private Outcome Wheel( Scrolled scroll )
    {
        // A step of the wheel begins and commits an edit of its own, so it waits while the grip, a slider or an edit is held.
        if ( IsHeld )
        {
            return Outcome.Consumed;
        }

        if ( scroll.Axis == ScrollAxis.Horizontal )
        {
            return Outcome.Consumed;
        }

        var box = Layout.Hit( scroll.Position );
        if ( box?.Widget is Slider slider )
        {
            if ( slider.Property == HighlightRingStyle.Property )
            {
                return _app.StepHighlightRadius( _ringWheel.Take( scroll ) );
            }

            if ( slider.Presentation != SliderPresentation.Track )
            {
                return ScrollLevel( slider, scroll );
            }

            var edit = BeginEdit( slider.Property );
            edit?.Preview( slider.Property,
                new PropertyValue.Number( Math.Clamp(
                    slider.Value +
                    scroll.Steps * slider.WheelStep *
                    (slider.Property == DomainTokens.DrawingPropertyNames.Rotation && scroll.Mods.HasFlag( Modifiers.Shift ) ? 15 : 1),
                    slider.Minimum, slider.Maximum ) ) );

            return edit?.Commit( ) ?? Outcome.Consumed;
        }

        if ( _root is List list )
        {
            var offset = Math.Clamp( list.Offset - _wheel.Take( scroll ), 0, Math.Max( 0, list.Items.Length - list.VisibleRows ) );
            Arrange( list with { Offset = offset }, Bounds );
        }

        return Outcome.Consumed;
    }

    private Outcome Key( KeyEvent key )
    {
        if ( Entry is not null )
        {
            return EntryKey( key );
        }

        if ( !Modal && _app.HandleForwardedShortcut( key ) is { } forwarded )
        {
            return forwarded;
        }

        if ( key.Key == KeyCode.Escape )
        {
            if ( _gesture.Edit is not null || _gesture is MovingGrip )
            {
                return Cancel( );
            }

            _tooltip.Click( );
            KeyboardFocusVersion++;
            Focus = null;
            _keyboardFocus = false;
            if ( Modal )
            {
                _app.Close( Id );
            }

            return Outcome.Consumed;
        }

        var box = Focus is null ? null : Layout.Find( Focus );
        if ( key.Key is KeyCode.Enter or KeyCode.Space )
        {
            // A dragged slider is the drag's until its release: typing its value would drop the drag's edit.
            if ( _gesture is DraggingSlider || box?.Widget is Slider { Presentation: not SliderPresentation.Track } )
            {
                return Outcome.Consumed;
            }

            return box?.Widget is Slider slider ? BeginEntry( slider ) : box is null ? Outcome.Consumed : Activate( box.Widget );
        }

        if ( box?.Widget is Slider focused && key.Key is KeyCode.ArrowLeft or KeyCode.ArrowRight )
        {
            return StepSlider( focused, key.Key == KeyCode.ArrowRight ? 1 : -1 );
        }

        return Navigate( key );
    }
}

file static class LocalNames
{
    internal const string Swatch = "swatch:";
}
