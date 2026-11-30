using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Chrome;

internal sealed partial class ToolbarPopupSurface
{
    protected override Outcome Activate( Widget widget )
    {
        var command = widget switch
        {
            Button button => button.Command,
            Toggle toggle => toggle.Command,
            _ => null
        };

        if ( command is null )
        {
            return base.Activate( widget );
        }

        if ( StampGlyphOf( command ) is { } glyph )
        {
            App.Close( Id );

            return App.Execute( PaletteCommandNames.Stamp, glyph );
        }

        if ( command.StartsWith( ChromeMenuNames.Action, StringComparison.Ordinal ) )
        {
            return ActivateChrome( command );
        }

        if ( command == StampNames.OpenMenu )
        {
            _pane = StampNames.Pane;
            Refresh( );
            FocusFirst( );

            return Outcome.Consumed;
        }

        if ( command.StartsWith( LocalNames.Pane, StringComparison.Ordinal ) )
        {
            _pane = command[LocalNames.Pane.Length..];
            App.NoteToolbarPane( _pane );
            Refresh( );
            FocusFirst( );

            return Outcome.Consumed;
        }

        if ( command.StartsWith( LocalNames.Canvas, StringComparison.Ordinal ) )
        {
            App.Close( Id );

            return App.OpenCanvasMenuPane( command[LocalNames.Canvas.Length..] );
        }

        if ( command.StartsWith( LocalNames.Board, StringComparison.Ordinal ) )
        {
            App.Close( Id );

            return App.Execute( CommandNames.SwitchBoard, new BoardId( command[LocalNames.Board.Length..] ) );
        }

        if ( command.StartsWith( ProtocolNames.Toolbar, StringComparison.Ordinal ) )
        {
            return base.Activate( widget );
        }

        if ( command.Contains( ':' ) )
        {
            var result = App.ToolbarPreference( command );
            Refresh( );

            return result;
        }

        App.Close( Id );

        return App.ActivateToolbar( command );
    }

    /// <summary>
    /// A handle press picks up its row; moving shows where it would land among the rows of its group, and releasing moves it there.
    /// Escape, a lost focus or a cancel put it back.
    /// </summary>
    private Outcome Drag( InputEvent input )
    {
        switch ( input )
        {
            case PointerButton { Pressed: true } press when _drag is null:
                _drag = (( Handle ) Layout.Hit( press.Position )!.Widget).Id[LocalNames.Drag.Length..];
                _dropIndex = Group( _drag )
                    .IndexOf( _drag );

                return Outcome.Consumed;
            case PointerMoved moved:
                _dropIndex = DropIndex( _drag!, moved.Position.Y );

                return Outcome.Consumed;
            case PointerButton { Button: MouseButton.Left, Pressed: false }:
                var item = _drag!;
                _drag = null;
                if ( _dropIndex ==
                     Group( item )
                         .IndexOf( item ) )
                {
                    return Outcome.Consumed;
                }

                var result = App.ToolbarPreference( LocalNames.Move + item + LocalNames.At + _dropIndex );
                Refresh( );

                return result;
            case KeyEvent { Key: KeyCode.Escape, Pressed: true }:
                _drag = null;

                return Outcome.Consumed;
            case InteractionCanceled or FocusChanged { Gained: false }:
                _drag = null;

                return base.Handle( input );
            default:
                return Outcome.Consumed;
        }
    }

    private System.Collections.Generic.List<string> Group( string id ) => ToolbarCatalog
        .EveryLayoutGroups( App.Toolbar )
        .Select( group => group
            .Names.Select( name => App.Commands.Get( name )
                .Id.Value )
            .ToList( ) )
        .First( ids => ids.Contains( id ) );

    /// <summary>The dragged row's place among the other rows of its group: one past every row whose middle is above the pointer.</summary>
    private int DropIndex( string dragged, float y )
    {
        var index = 0;
        foreach ( var other in Group( dragged )
                     .Where( id => id != dragged ) )
        {
            var row = Layout.Find( WidgetIds.Item + other );

            // A row scrolled out of view lies above the pointer when it comes before the first visible row.
            index += row is null ? _rows.IndexOf( LocalNames.Item + other ) < ListOffset ? 1 : 0 : row.Bounds.Center.Y < y ? 1 : 0;
        }

        return index;
    }

    public override string Cursor( Point2 point ) => _drag is not null ? "grabbing" :
        Layout.Hit( point )
            ?.Widget is Handle ? "grab" : base.Cursor( point );

    /// <summary>While a row is dragged, it is tinted and a line marks where it would land.</summary>
    public override void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        base.Build( builder, layout );
        if ( _drag is null )
        {
            return;
        }

        if ( Layout.Find( WidgetIds.Item + _drag ) is { } row )
        {
            builder.Add( new( new( NodeLayer.Overlay, Id.Value + LocalNames.DragRow, 0 ), row.Bounds, NodeSpace.Screen,
                new WidgetVisual( WidgetKinds.DragRow, "" ) ) );
        }

        var others = Group( _drag )
            .Where( id => id != _drag )
            .ToList( );

        float? line = _dropIndex < others.Count && Layout.Find( WidgetIds.Item + others[_dropIndex] ) is { } next ? next.Bounds.Top :
            _dropIndex > 0 && Layout.Find( WidgetIds.Item + others[_dropIndex - 1] ) is { } previous ? previous.Bounds.Bottom : null;

        if ( line is { } y )
        {
            builder.Add( new( new( NodeLayer.Overlay, Id.Value + LocalNames.Drop, 0 ), new( Bounds.Left + 10, y - 3, Bounds.Right - 10, y + 3 ),
                NodeSpace.Screen, new WidgetVisual( WidgetKinds.DropLine, "" ) ) );
        }
    }

    public override void Reflow( )
    {
        if ( ChromeMenuNames.IsPane( _pane ) && _lastChrome != ChromeBasis ||
             _lastSize != App.Viewport.Size || _lastScale != CoordinateScale || _lastLocked != App.ToolLocked ||
             !ReferenceEquals( _lastCommands, App.Commands ) ||
             HaveStepRowsChanged( ) ||
             _pane == TokenNames.Settings && (_lastPresetToasts != App.PresetToasts || _lastHudPlace != App.InputHudPosition) ||
             _pane == StatusBarNames.Pane && !ReferenceEquals( _lastStatusOptions, App.StatusBarOptions ) ||
             _pane == TokenNames.Style &&
             (!ReferenceEquals( _lastSession, App.Session ) ||
              _lastSelection != App.Selection ||
              !ReferenceEquals( _lastTyped, App.TypedShape ) ||
              !ReferenceEquals( _lastPreview, App.PreviewTools ) ||
              _lastEraser != App.Eraser ||
              _lastNote != (App.StickyNoteArmed, App.NextNoteColor) ||
              _lastPresentation != (App.PresentationMode, App.SpotlightMagnification, App.ClickRadius, App.Viewport.Frozen is not null) ||
              _lastPalettes != App.Palettes) )
        {
            Refresh( );
        }
    }

    public override Outcome Handle( InputEvent input )
    {
        Reflow( );
        if ( _drag is not null ||
             input is PointerButton { Button: MouseButton.Left, Pressed: true } &&
             _pane == TokenNames.Customize &&
             Layout.Hit( (( PointerButton ) input).Position )
                 ?.Widget is Handle )
        {
            return Drag( input );
        }

        if ( input is KeyEvent { Key: KeyCode.Escape, Pressed: true } && _pane != TokenNames.Overflow && !_standalone && !HasValueEdit )
        {
            _pane = "overflow";
            Refresh( );
            FocusFirst( );

            return Outcome.Consumed;
        }

        return base.Handle( input );
    }
}

file static class LocalNames
{
    internal const string At = "@";

    internal const string Board = "board:";

    internal const string Canvas = "canvas:";

    internal const string Drag = "drag:";

    internal const string DragRow = ":drag-row";

    internal const string Drop = ":drop";

    internal const string Item = "item:";

    internal const string Move = "move:";

    internal const string Pane = "pane:";
}
