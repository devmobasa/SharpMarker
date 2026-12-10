using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using DomainTokens = global::SharpMarker.Domain;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Menus;

internal sealed partial class ContextMenuSurface
{
    public void Reflow( )
    {
        if ( _lastSize != _app.Size || _lastFree != _app.FreeArea )
        {
            _root.Hover = null;
            _sub?.Hover = null;
            _pressed = null;
            _pending = null;
            Layout( );
        }
    }

    public long? NextDeadline( long now ) => _pending?.Due;

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var state = _app.VisualState;
        var key = new PaintKey( state, _root.PaintKey, _sub?.PaintKey, _open, _covers, _inSub,
            _keyboard );

        if ( _painted.IsDefault || key != _paintKey )
        {
            if ( _rowsFor != (state, _open, _covers) )
            {
                _rowsFor = (state, _open, _covers);
                _rowVisuals.Clear( );
                _rowNodes.Clear( );
            }

            _paintBuilder.Clear( );
            Paint( _paintBuilder );
            _painted = _paintBuilder.Build( );
            _paintKey = key;
        }

        foreach ( var node in _painted )
        {
            builder.Add( node );
        }
    }

    private void Paint( DisplayListBuilder builder )
    {
        var root = _root.Bounds;
        var hint = new WidgetVisual( WidgetKinds.Hint, DisabledReason( ) ?? _app.UiText.ContextMenu.Footer ) { Look = Widgets.WidgetLook.Action };
        builder.Add( new( new( NodeLayer.Overlay, LocalNames.MenuPanel, 0 ), root, NodeSpace.Screen, PanelVisual ) );
        builder.Add( new( new( NodeLayer.Overlay, LocalNames.MenuSummary, 0 ), new( root.Left, root.Top, root.Right, root.Top + Header ), NodeSpace.Screen,
            new WidgetVisual( WidgetKinds.PanelHeader, _title ?? _app.Scene.Name ) { Detail = _title is null ? _app.MenuDetail : null } ) );

        builder.Add( new( new( NodeLayer.Overlay, LocalNames.MenuFooter, 0 ), new( root.Left, root.Bottom - Footer, root.Right, root.Bottom ), NodeSpace.Screen,
            hint ) );

        Rows( builder, _root, 0, SurfaceNames.Menu );
        if ( _sub is { } sub )
        {
            builder.Add( new( new( NodeLayer.Overlay, LocalNames.MenuSubmenu, 0 ), sub.Bounds, NodeSpace.Screen, PanelVisual ) );
            Rows( builder, sub, SubmenuRows, LocalNames.MenuSubmenu );
            if ( _covers )
            {
                builder.Add( new( new( NodeLayer.Overlay, LocalNames.MenuSubmenuFooter, 0 ),
                    new( sub.Bounds.Left, sub.Bounds.Bottom - Footer, sub.Bounds.Right, sub.Bounds.Bottom ), NodeSpace.Screen, hint ) );
            }
        }
    }

    private void Rows( DisplayListBuilder builder, MenuColumn column, int first, string owner )
    {
        var bounds = column.Bounds;
        var top = bounds.Top + column.Header;
        for ( var index = column.Scroll; index < column.Count && index < column.Scroll + column.VisibleRows; index++ )
        {
            var bottom = top + column.HeightAt( index );
            builder.Add( RowNode( column, first, index, new( bounds.Left, top, bounds.Right, bottom ) ) );
            top = bottom;
        }

        ScrollIndicator.Build( builder, owner, new( bounds.Left, bounds.Top + column.Header, bounds.Right, bounds.Bottom - column.Footer ), column.Scroll,
            column.VisibleRows, column.Count, column.LastOffset );
    }

    /// <summary>
    /// A row's node. The current row carries the focus ring after a key and the hover plate after the pointer; the row whose submenu is open
    /// keeps the plate too.
    /// </summary>
    private DisplayNode RowNode( MenuColumn column, int first, int index, Rect2 bounds )
    {
        var key = first + index;
        if ( !_rowVisuals.TryGetValue( key, out var visual ) )
        {
            visual = MenuRow( column.Entries[index] );
            _rowVisuals.Add( key, visual );
        }

        var sub = first == SubmenuRows;
        var current = index == column.Focus && sub == _inSub;
        var focused = current && _keyboard;
        var hovered = current && !_keyboard || !sub && _sub is not null && index == _parent;
        if ( visual.Kind != WidgetKinds.Separator && (visual.Focused != focused || visual.Hovered != hovered) )
        {
            visual = visual with { Focused = focused, Hovered = hovered };
        }

        if ( _rowNodes.TryGetValue( key, out var node ) && node.Bounds == bounds && ReferenceEquals( node.Payload, visual ) )
        {
            return node;
        }

        node = new( new( NodeLayer.Overlay, LocalNames.MenuRow, key ), bounds, NodeSpace.Screen, visual );
        _rowNodes[key] = node;

        return node;
    }

    /// <summary>
    /// A menu row: icon column, label, and right-aligned either the submenu's live summary and chevron or the first shortcut badge.
    /// Separators and a covering submenu's Back row use the same panel look.
    /// </summary>
    private WidgetVisual MenuRow( MenuEntry entry )
    {
        if ( !entry.Actionable )
        {
            return new( WidgetKinds.Separator, "" ) { Look = Widgets.WidgetLook.Action };
        }

        var command = entry.Command;
        var availability = command is null ? Availability.Yes : _app.Availability( command, entry.Value );
        var back = entry.Back;
        var opens = entry.Pane is not null && !back;

        // A submenu row keeps its own name; its live summary is separate detail painted before the chevron.
        var label = back ? _app.UiText.ContextMenu.Back : RowLabel( entry );

        return new( WidgetKinds.Command, label, availability.Available )
        {
            Look = back ? Widgets.WidgetLook.Back : Widgets.WidgetLook.Action,
            IconKey = back ? null : MenuEntries.Icon( entry, _app.Session.Tools.CurrentTool ),
            Detail = opens ? PaneSummary( entry.Pane! ) : null,
            Opens = opens,

            // A row for a board or page of the boards panel says what it does to that one, not whether the shown one has it.
            Destructive =
                command == CommandNames.ClearCanvas || entry.Value is BoardId or SceneId && command is CommandNames.DeleteBoard or CommandNames.DeleteScene,
            Checked = entry.Selected ?? (
                command is null or CommandNames.MovePageToBoard or CommandNames.CopyPageToBoard ||
                ShowsToggleState( entry ) ||
                entry.Value is SceneId or PageTransfer ||
                entry.Value is BoardId && command != CommandNames.SwitchBoard
                    ? null
                    : Chosen( entry )),
            Shortcut = command is null || entry.Value is not null ? null : FirstBinding( command )
        };
    }

    /// <summary>A command row's label: the entry's own for a row with its own words, else the command's, which for a toggle says what it does next.</summary>
    private string RowLabel( MenuEntry entry ) =>
        _custom is null && entry is { Command: { } command, Value: null, Caption: null } ? _app.RowLabel( _app.Commands.Get( command ) ) : entry.Label;

    /// <summary>A toggle's row says what running it does next, so it carries no check.</summary>
    private bool ShowsToggleState( MenuEntry entry ) => entry is { Command: { } command, Value: null } && _app.Commands.Get( command ) is { Toggle: not null };

    /// <summary>Whether a row is the one chosen now: the shown board among the boards, or a command that is on.</summary>
    private bool Chosen( MenuEntry entry )
    {
        if ( entry.Selected is { } selected )
        {
            return selected;
        }

        if ( entry is { Command: CommandNames.SwitchBoard, Value: BoardId board } )
        {
            return board == _app.ActiveBoard;
        }

        return entry.Command is { } command && _app.IsChecked( command );
    }

    /// <summary>The menu shows one chord per row so its badges stay short and aligned; help and the palette list them all.</summary>
    private string? FirstBinding( string command )
    {
        var definition = _app.Commands.Get( command );
        if ( definition.HelpBindingOverride is { } shown )
        {
            return shown;
        }

        var chords = _app.Commands.Bindings( definition.Id );

        return chords.IsDefaultOrEmpty ? null : chords[0].Display;
    }

    /// <summary>Why the row under the pointer, in either panel, or else the current row is unavailable, for the footer.</summary>
    private string? DisabledReason( )
    {
        var (column, index) = _sub is { Hover: { } sub } ? (_sub, sub) : _root.Hover is { } root ? (_root, root) : (Current, Current.Focus);

        return index >= 0 && index < column.Count && column.Entries[index] is { Command: { } command } entry
            ? _app.Availability( command, entry.Value )
                .Text
            : null;
    }

    private string PresentationSummary( )
    {
        if ( _app.Presentation == PresentationMode.None )
        {
            return _app.UiText.ContextMenu.Off;
        }

        return UiLabels.PresentationName( _app.Presentation, _app.UiText.Labels );
    }

    private string PaneSummary( string pane ) => pane switch
    {
        TokenNames.Tool => _app.ToolName,
        TokenNames.Background => _app.Session.Document.BoardOf( _app.Scene ).Name,
        TokenNames.Present => PresentationSummary( ),
        TokenNames.Zoom => _app.Zoom <= 1 ? _app.UiText.ContextMenu.Off : FormattableString.Invariant( $"{_app.Zoom * 100:0}%" ),
        TokenNames.Scenes => UiLabels.PagePosition( _app.Session.Document, _app.Scene, _app.UiText.Labels ),
        TokenNames.Share => _app.UiText.ContextMenu.PNG,
        TokenNames.Selection => _app.UiText.ContextMenu.Selected( _app.SelectionCount ),
        _ => ""
    };
}

file static class LocalNames
{
    internal const string MenuFooter = "menu:footer";

    internal const string MenuPanel = "menu:panel";

    internal const string MenuRow = "menu:row";

    internal const string MenuSubmenu = "menu:submenu";

    internal const string MenuSubmenuFooter = "menu:submenu-footer";

    internal const string MenuSummary = "menu:summary";
}
