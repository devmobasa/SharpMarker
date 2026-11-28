using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;

namespace SharpMarker.Interaction.Pickers;

internal sealed partial class ShortcutCaptureSurface
{
    private const int DragRows = 10;

    private const int RefusalRow = 9;

    private const int ApplyChoice = 5;

    private const int ChoiceRow = 6;

    private bool _dragFocus;

    private DragModifier? _pendingDrag;

    private int? _dragPressed;

    private bool HasDragChoice => DragShortcutBindings.ToolFor( command.Id ) is not null;

    private int ExtraDragRows
    {
        get
        {
            var width = MathF.Max( 1, MathF.Min( Width, app.FreeArea.Width ) - 2 * Padding );
            var used = 0f;
            var extra = 0;
            foreach ( var drag in ToolDragShortcuts.ForCommand( app.DrawingConfig, command.Id, app.UiText.Drag.Shortcuts ) )
            {
                var chip = MathF.Min( width, ChipWidth( drag ) );
                if ( used > 0 && used + chip > width )
                {
                    extra++;
                    used = 0;
                }

                used += chip + ChipGap;
            }

            return extra;
        }
    }

    private DragModifier ChosenDrag => _pendingDrag ?? CurrentDrag( );

    private DragModifier CurrentDrag( )
    {
        var tool = DragShortcutBindings.ToolFor( command.Id );
        foreach ( var modifier in Enum.GetValues<DragModifier>( ) )
        {
            if ( modifier != DragModifier.None && app.DrawingConfig.LeftDragBinding( modifier ).Tool == tool )
            {
                return modifier;
            }
        }

        return DragModifier.None;
    }

    private Outcome? HandleDragKey( KeyEvent key )
    {
        if ( !HasDragChoice )
        {
            return null;
        }

        if ( key.Key == KeyCode.Tab )
        {
            _dragFocus = !_dragFocus;

            return Outcome.Consumed;
        }

        if ( !_dragFocus )
        {
            return null;
        }

        switch ( key.Key )
        {
            case KeyCode.Escape:
                app.Close( Id );

                break;
            case KeyCode.ArrowLeft or KeyCode.ArrowUp:
                _pendingDrag = ( DragModifier ) Math.Max( 0, ( int ) ChosenDrag - 1 );

                break;
            case KeyCode.ArrowRight or KeyCode.ArrowDown:
                _pendingDrag = ( DragModifier ) Math.Min( ( int ) DragModifier.Tab, ( int ) ChosenDrag + 1 );

                break;
            case KeyCode.Enter or KeyCode.Space:
                return ApplyDrag( );
        }

        return Outcome.Consumed;
    }

    private Outcome ApplyDrag( )
    {
        var modifier = ChosenDrag;
        app.Close( Id );

        return app.ChooseToolDrag( command, modifier );
    }

    private int? DragAt( Point2 point )
    {
        if ( !HasDragChoice )
        {
            return null;
        }

        for ( var index = 0; index <= ApplyChoice; index++ )
        {
            if ( DragBounds( Bounds, index ).Contains( point ) )
            {
                return index;
            }
        }

        return null;
    }

    private Outcome? DragClick( PointerButton button )
    {
        var choice = DragAt( button.Position );
        if ( choice is null && _dragPressed is null )
        {
            return null;
        }

        if ( button.Pressed )
        {
            _dragPressed = choice;
        }
        else
        {
            var pressed = _dragPressed;
            _dragPressed = null;
            if ( pressed is not null && pressed == choice )
            {
                if ( choice == ApplyChoice )
                {
                    return ApplyDrag( );
                }

                _pendingDrag = ( DragModifier ) choice!.Value;
                _dragFocus = true;
            }
        }

        return Outcome.Consumed;
    }

    private Rect2 DragBounds( Rect2 card, int index )
    {
        if ( index == ApplyChoice )
        {
            return Row( card, 8 + ExtraDragRows );
        }

        var row = Row( card, ChoiceRow + ExtraDragRows );
        var width = row.Width / ApplyChoice;

        return new( row.Left + index * width, row.Top, row.Left + (index + 1) * width - 2, row.Bottom );
    }

    private string CurrentShortcutDescription( string keys )
    {
        var drags = ToolDragShortcuts.ForCommand( app.DrawingConfig, command.Id, app.UiText.Drag.Shortcuts );
        if ( keys.Length == 0 && !drags.IsEmpty )
        {
            return app.UiText.Drag.Shortcuts.DrawsOne( keys, string.Join( " / ", drags ) );
        }

        return app.UiText.Shortcuts.Now( keys );
    }

    private void BuildDrags( DisplayListBuilder builder, Rect2 bounds, string keys )
    {
        if ( !HasDragChoice )
        {
            return;
        }

        var text = app.UiText.Drag.Shortcuts;
        var drags = ToolDragShortcuts.ForCommand( app.DrawingConfig, command.Id, text );
        var summary = drags.IsEmpty || keys.Length == 0 ? "" : text.DrawsOne( keys, string.Join( " / ", drags ) );
        AddDragNode( builder, Row( bounds, 3 ), 0, new( WidgetKinds.Hint, summary ) );
        BuildDragChips( builder, bounds, drags );
        AddDragNode( builder, Row( bounds, 5 + ExtraDragRows ), 1, new( WidgetKinds.Hint, text.DragWith ) );
        for ( var index = 0; index < ApplyChoice; index++ )
        {
            var modifier = ( DragModifier ) index;
            var label = modifier == DragModifier.None ? text.None : DragShortcutText.Modifier( modifier );
            AddDragNode( builder, DragBounds( bounds, index ), index + 2, new( WidgetKinds.Button, label, Focused: _dragFocus && modifier == ChosenDrag )
            {
                Look = WidgetLook.Segment,
                Checked = modifier == ChosenDrag,
                Centered = true
            } );
        }

        AddDragNode( builder, Row( bounds, 7 + ExtraDragRows ), 7, new( WidgetKinds.Hint, PendingDescription( ) ) );
        AddDragNode( builder, DragBounds( bounds, ApplyChoice ), 8, new( WidgetKinds.Button, text.ApplyDrag ) { Look = WidgetLook.Pill, Centered = true } );
        if ( _refusal is null )
        {
            AddDragNode( builder, Row( bounds, RefusalRow + ExtraDragRows ), 9, new( WidgetKinds.Hint, text.ChooseDragHint ) );
        }
    }

    private string PendingDescription( )
    {
        var tool = DragShortcutBindings.ToolFor( command.Id )!.Value;
        var previous = app.DrawingConfig.LeftDragBinding( ChosenDrag ).Tool;
        var displaced = ChosenDrag != DragModifier.None && previous != tool ? app.UiText.Drag.Tools[previous] : null;
        var text = app.UiText.Drag.Shortcuts;
        var gesture = ChosenDrag == DragModifier.None ? text.None : text.Gesture( new( DragSettingNames.Left, ChosenDrag, null ) );

        return text.Assigned( gesture, app.UiText.Drag.Tools[tool], displaced );
    }

    private static void AddDragNode( DisplayListBuilder builder, Rect2 bounds, int index, WidgetVisual visual ) =>
        builder.Add( new( new( NodeLayer.Overlay, LocalNames.DragChoice, index ), bounds, NodeSpace.Screen, visual ) );

    private void BuildDragChips( DisplayListBuilder builder, Rect2 bounds, System.Collections.Immutable.ImmutableArray<string> drags )
    {
        var row = Row( bounds, 4 );
        var line = 4;
        var left = row.Left;
        for ( var index = 0; index < drags.Length; index++ )
        {
            var width = MathF.Min( row.Width, ChipWidth( drags[index] ) );
            if ( left > row.Left && left + width > row.Right )
            {
                row = Row( bounds, ++line );
                left = row.Left;
            }

            var right = left + width;
            builder.Add( new( new( NodeLayer.Overlay, LocalNames.DragChip, index ), new( left, row.Top, right, row.Bottom ), NodeSpace.Screen,
                new WidgetVisual( WidgetKinds.Button, drags[index] ) { Look = WidgetLook.Pill, Centered = true } ) );
            left = right + ChipGap;
        }
    }
}

file static class LocalNames
{
    internal const string DragChoice = "shortcut-capture:drag-choice";

    internal const string DragChip = "shortcut-capture:drag-chip";
}
