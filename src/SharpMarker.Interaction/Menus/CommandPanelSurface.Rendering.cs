using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Menus;

internal sealed partial class CommandPanelSurface
{
    private string HelpDetail( )
    {
        var text = _app.UiText.CommandPanel;
        if ( Quick )
        {
            return text.UsefulKeys;
        }

        return _query.Length == 0 ? text.TypeToFilter : text.Filter( _query );
    }

    private string HelpFooter( )
    {
        if ( Quick )
        {
            return QuickHint( );
        }

        var text = _app.UiText.CommandPanel;

        return Count == 0 ? text.NoShortcutsMatchEnterSearches : text.TypeToFilterScrollF1EscapeClose;
    }

    private Outcome Activate( )
    {
        if ( Count == 0 || Id.Value == SurfaceNames.Help || !Available( _focus ) )
        {
            return Outcome.Consumed;
        }

        if ( _results.TryGetValue( _focus, out var result ) )
        {
            return ActivateResult( result );
        }

        var name = RowCommand( _focus )!;
        if ( Id.Value == SurfaceNames.Palette &&
             (name == PaletteCommandNames.UseSeveralMonitors || !IsStepCommand( name )) &&
             !_app.Availability( name )
                 .Available )
        {
            return Outcome.Consumed;
        }

        if ( Id.Value == SurfaceNames.Palette && IsStepCommand( name ) )
        {
            EnterStep( name );

            return Outcome.Consumed;
        }

        _app.Close( Id );

        return _app.Execute( name, _anchor, fromPalette: Id.Value == SurfaceNames.Palette );
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var state = _app.VisualState;
        var key = (_bounds, _focus, _scroll, _hover, _pressed, _query, _keyboard);
        if ( _painted.IsDefault || state != _paintState || key != _paintKey )
        {
            if ( _rowsFor != (state, _query) )
            {
                _rowsFor = (state, _query);
                _rowVisuals.Clear( );
                _rowNodes.Clear( );
            }

            _paintBuilder.Clear( );
            Paint( _paintBuilder );
            _painted = _paintBuilder.Build( );
            _paintState = state;
            _paintKey = key;
        }

        if ( LandingElapsed( _app.Clock.Timestamp ) is not { } elapsed )
        {
            foreach ( var node in _painted )
            {
                builder.Add( node );
            }

            return;
        }

        // The thrusters and their smoke are drawn under the chrome, so the toolbar, the status line and the panel itself cover them.
        // They are not part of the panel and may drift out of the free area, so they have an owner of their own.
        var landing = PaletteLanding.Visual( _bounds, RoomAbove, elapsed, LandingStyle );
        var reach = PaletteLanding.Bounds( _bounds, SurfaceCoordinates.Scale( layout.Viewport, 1 / CoordinateScale ), LandingStyle );
        builder.Add( new( new( NodeLayer.Presentation, LocalNames.PaletteLanding, 0 ), reach, NodeSpace.Screen, landing ) );

        var lift = PaletteLanding.Lift( elapsed, RoomAbove, LandingStyle );
        foreach ( var node in _painted )
        {
            builder.Add( lift == 0 ? node : node with { Bounds = Lifted( node.Bounds, lift ) } );
        }
    }

    private void Paint( DisplayListBuilder builder )
    {
        builder.Add( new( new( NodeLayer.Overlay, Id.Value + LocalNames.Panel, 0 ), _bounds,
            NodeSpace.Screen, StyledHelp( new WidgetVisual( WidgetKinds.Panel, "" ) ) ) );
        if ( Id.Value == SurfaceNames.Palette )
        {
            PaintPaletteHeader( builder );
        }

        if ( Id.Value == SurfaceNames.Help )
        {
            builder.Add( new( new( NodeLayer.Overlay, LocalNames.HelpTitle, 0 ),
                new( ContentBounds.Left, ContentBounds.Top, ContentBounds.Right, ContentBounds.Top + Header ),
                NodeSpace.Screen,
                StyledHelp( new WidgetVisual( WidgetKinds.PanelHeader, Quick ? _app.UiText.CommandPanel.QuickHelp : _app.UiText.CommandPanel.KeyboardHelp )
                {
                    Detail = HelpDetail( )
                } ) ) );

            if ( HelpSearchBounds is { } search )
            {
                var label = _app.Commands.Get( CommandNames.OpenCommandPalette ).Label + "  " + _app.PaletteKey;
                builder.Add( new( new( NodeLayer.Overlay, LocalNames.HelpSearch, 0 ), search, NodeSpace.Screen,
                    StyledHelp( new WidgetVisual( WidgetKinds.ActionButton, label ) { Centered = true } ) ) );
            }

            builder.Add( new( new( NodeLayer.Overlay, LocalNames.HelpFooter, 0 ),
                new( ContentBounds.Left, ContentBounds.Bottom - Footer, ContentBounds.Right, ContentBounds.Bottom ),
                NodeSpace.Screen,
                StyledHelp( new WidgetVisual( WidgetKinds.Hint, HelpFooter( ) ) { Look = Widgets.WidgetLook.Action } ) ) );
        }

        var top = ContentBounds.Top + Header;
        var right = ContentBounds.Right - (FocusedThumbnail is null ? 0 : PaletteLayoutNames.ThumbnailWidth);
        for ( var index = _scroll; index < Count && index < _scroll + VisibleRows; index++ )
        {
            builder.Add( RowNode( index, new( ContentBounds.Left, top, right, top + RowHeight ) ) );
            top += RowHeight;
        }

        PaintThumbnail( builder );

        ScrollIndicator.Build( builder, Id.Value,
            new( ContentBounds.Left, ContentBounds.Top + Header, ContentBounds.Right, ContentBounds.Bottom - Footer ), _scroll, VisibleRows,
            Count, LastOffset );
    }

    private DisplayNode RowNode( int index, Rect2 bounds )
    {
        if ( !_rowVisuals.TryGetValue( index, out var visual ) )
        {
            visual = StyledHelp( Row( index ) );
            _rowVisuals.Add( index, visual );
        }

        var focused = index == _focus && _keyboard && Available( index );
        var hovered = index == _focus && !_keyboard && Available( index );
        if ( visual.Focused != focused || visual.Hovered != hovered )
        {
            visual = visual with { Focused = focused, Hovered = hovered };
        }

        if ( _rowNodes.TryGetValue( index, out var node ) && node.Bounds == bounds && ReferenceEquals( node.Payload, visual ) )
        {
            return node;
        }

        node = new( new( NodeLayer.Overlay, Id.Value + LocalNames.Row, index ), bounds, NodeSpace.Screen, visual );
        _rowNodes[index] = node;

        return node;
    }

    private string? RowCommand( int index ) => Grouped ? _help[index].Command?.Name : null;

    private string Bindings( string command )
    {
        var definition = _app.Commands.Get( command );
        var chords = _app.Commands.Bindings( definition.Id );
        var keys = definition.HelpBindingOverride ?? string.Join( " / ", chords.Select( chord => chord.Display ) );
        keys = ToolDragShortcuts.WithKeys( _app.DrawingConfig, definition.Id, _app.UiText.Drag.Shortcuts, keys );

        return Quick && keys.Length == 0 ? _app.UiText.CommandPanel.NotBound : keys;
    }

    private string QuickHint( ) => _app.UiText.CommandPanel.EscapeCloseScroll( Bindings( CommandNames.ToggleQuickHelp ) );

    private WidgetVisual Row( int index )
    {
        if ( _results.TryGetValue( index, out var result ) )
        {
            var emphasis = result.Decoration is null ? Emphasis( result.Label ) : null;

            return result.Visual( GroupTitle( result.Kind ), StepCommand is not null, emphasis );
        }

        if ( Grouped && _help[index] is { Gesture: { } gesture, Action: { } action } )
        {
            return new( _help[index].Typing ? WidgetKinds.HelpTyping : WidgetKinds.HelpGesture, gesture ) { Detail = action };
        }

        if ( Grouped && _help[index].Command is null )
        {
            return new( WidgetKinds.SectionHeader, _help[index]
                .Category.ToUpperInvariant( ) );
        }

        var command = RowCommand( index );
        var availability = command is null || Id.Value == SurfaceNames.Help ? Availability.Yes : _app.Availability( command );
        if ( Id.Value == SurfaceNames.Palette && command is not null )
        {
            // Palette rows look like menu rows: an icon, the label, the category (or Recent) and every shortcut. A toggle's label says what
            // running it does next, so it carries no check; the parts of the label the query matched are emphasised.
            var definition = _app.Commands.Get( command );
            var label = Label( index );

            return new( WidgetKinds.Command, label, availability.Available )
            {
                Look = Widgets.WidgetLook.Action,
                IconKey = MenuEntries.CommandIcon( command ),
                Detail = PaletteDetail( definition ),
                Opens = IsStepCommand( command ),
                Destructive = command == CommandNames.ClearCanvas,
                Checked = definition.Toggle is null ? _app.IsChecked( command ) : null,
                Shortcut = Bindings( command ),
                Decoration = Emphasis( label, IsCloseMatch( index ) )
            };
        }

        return new( WidgetKinds.Command, Label( index ), availability.Available )
        {
            Look = Widgets.WidgetLook.ListRow,
            Destructive = command == CommandNames.ClearCanvas,
            Checked = command is null ? null : _app.IsChecked( command ),
            Shortcut = command is null ? null : Bindings( command )
        };
    }

    private string Label( int index )
    {
        if ( _help[index].Command is not { } command )
        {
            return _help[index].Category;
        }

        return Id.Value == SurfaceNames.Help ? command.Label : _app.RowLabel( command );
    }

    /// <summary>The parts of a palette row's label the query matched, or none.</summary>
    private LabelEmphasis? Emphasis( string label, bool close = false ) =>
        CommandCatalog.Emphasis( label, _query, close ) is { IsEmpty: false } runs ? new( runs ) : null;

    private bool IsCloseMatch( int index ) => _help[index].Category == _app.UiText.CommandPanel.CloseMatches;

    private string? DisabledReason( )
    {
        var index = _focus;
        if ( index < 0 || index >= Count )
        {
            return null;
        }

        if ( _results.TryGetValue( index, out var result ) )
        {
            return result.Availability.Text;
        }

        var command = RowCommand( index );

        return command is null ? null : _app.Availability( command ).Text;
    }

    /// <summary>
    /// Once a tick reaches the due frame, the landing asks for the next 16 ms step, then for one more frame as it ends, which removes
    /// the thrusters, and then for none.
    /// </summary>
    private void ScheduleFrame( long now )
    {
        if ( _landing is not { } landing || !landing.Reached( now ) )
        {
            return;
        }

        var elapsed = landing.Elapsed( now );
        landing.WakeAt( PaletteLanding.Animating( elapsed ) ? FrameSchedule.NextFrame( elapsed, PaletteLanding.TotalMs ) : null );
    }

    public long? NextDeadline( long now ) => _preview.Pending is { } pending ? Math.Min( _landing?.Due ?? long.MaxValue, pending.Due ) : _landing?.Due;
}

file static class LocalNames
{
    internal const string HelpFooter = "help:footer";

    internal const string HelpSearch = "help:search";

    internal const string HelpTitle = "help:title";

    internal const string PaletteLanding = "palette-landing";

    internal const string Panel = ":panel";

    internal const string Row = ":row";
}

/// <summary>Help and Quick help share settings-aware touch rows alongside their command groups.</summary>
internal sealed partial class HelpRows( ICommandPanelContext app, bool quick, string query, Func<string, string> bindings )
{
    private static readonly CommandCategoryId[] HelpOrder =
    [
        CommandCategoryId.Tools, CommandCategoryId.Style, CommandCategoryId.Edit, CommandCategoryId.Input, CommandCategoryId.Present,
        CommandCategoryId.Boards, CommandCategoryId.Zoom, CommandCategoryId.View, CommandCategoryId.Pages, CommandCategoryId.Share,
        CommandCategoryId.Session, CommandCategoryId.Toolbar, CommandCategoryId.App
    ];

    internal ImmutableArray<CommandPanelRow> Build( )
    {
        if ( quick )
        {
            return WithContextEntries( QuickEntries( ) );
        }

        var tokens = query.Split( ' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );
        var matching = app
            .Commands.Help( )
            .Where( command => tokens.All( token =>
                string.Join( ' ', command.Label, command.Category, command.HelpSearchText, command.Specification.InvariantAliases, bindings( command.Name ) )
                    .Contains( token, StringComparison.OrdinalIgnoreCase ) ) );

        var builder = ImmutableArray.CreateBuilder<CommandPanelRow>( );
        foreach ( var group in matching
                     .GroupBy( command => command.Specification.CategoryId )
                     .OrderBy( group => Array.IndexOf( HelpOrder, group.Key ) is var order and >= 0 ? order : HelpOrder.Length ) )
        {
            var caption = group.First( ).Category;
            builder.Add( new( caption, null ) );
            builder.AddRange( group.Select( command => new CommandPanelRow( caption, command ) ) );
        }

        return WithContextEntries( builder.ToImmutable( ) );
    }

    private ImmutableArray<CommandPanelRow> WithContextEntries( ImmutableArray<CommandPanelRow> commands )
    {
        var navigation = WithPanEntry( commands );
        var touch = WithTouchEntries( navigation );
        var text = WithTextEntries( touch );
        var monitors = WithMonitorEntry( text );
        var paste = WithPasteEntries( monitors );

        return WithShapeStyleEntry( paste );
    }

    private ImmutableArray<CommandPanelRow> WithPanEntry( ImmutableArray<CommandPanelRow> commands )
    {
        var text = app.UiText.Zoom;
        var category = quick ? app.UiText.CommandPanel.Navigation : app.Commands.Get( CommandNames.ZoomIn ).Category;
        if ( !app.PanButtonsVisible || !MatchesTouch( text.PanHelpLabel, text.PanHelpAction, category ) )
        {
            return commands;
        }

        return InsertHelpEntry( commands, category, text.PanHelpLabel, text.PanHelpAction );
    }

    private ImmutableArray<CommandPanelRow> WithMonitorEntry( ImmutableArray<CommandPanelRow> commands )
    {
        var text = app.UiText.CommandPanel;
        var category = quick ? text.Navigation : app.Commands.Get( CommandNames.FocusNextOutput ).Category;
        if ( !app.IncludesNewMonitors || !MatchesTouch( text.IncludeNewMonitors, text.IncludeNewMonitorsHelp, category ) )
        {
            return commands;
        }

        return InsertHelpEntry( commands, category, text.IncludeNewMonitors, text.IncludeNewMonitorsHelp );
    }

    private static ImmutableArray<CommandPanelRow> InsertHelpEntry( ImmutableArray<CommandPanelRow> commands, string category, string label, string action,
        bool typing = false )
    {
        var heading = 0;
        while ( heading < commands.Length && commands[heading].Category != category )
        {
            heading++;
        }

        if ( heading == commands.Length )
        {
            commands = commands.Add( new( category ) );
        }

        return commands.Insert( heading + 1, new( category, Gesture: label, Action: action, Typing: typing ) );
    }

    private ImmutableArray<CommandPanelRow> QuickEntries( )
    {
        var builder = ImmutableArray.CreateBuilder<CommandPanelRow>( );
        Add( app.UiText.CommandPanel.Drawing, [
            CommandNames.EnterPenMode, CommandNames.EnterObjectEraserMode, CommandNames.EnterLineMode, CommandNames.EnterArrowMode,
            CommandNames.EnterRectangleMode, CommandNames.EnterEllipseMode
        ] );

        Add( app.UiText.CommandPanel.Actions,
            [CommandNames.Undo, CommandNames.ClearCanvas, CommandNames.EnterTextMode, CommandNames.ToggleCheckbox, CommandNames.FindText, CommandNames.Exit] );
        Add( app.UiText.CommandPanel.Navigation, [CommandNames.PreviousBoard, CommandNames.NextBoard, CommandNames.PreviousScene,
             CommandNames.NextScene, CommandNames.ToggleHelp] );

        return builder.ToImmutable( );

        void Add( string category, string[] names )
        {
            builder.Add( new( category, null ) );
            builder.AddRange( names.Select( name => new CommandPanelRow( category, app.Commands.Get( name ) ) ) );
        }

    }

    private ImmutableArray<CommandPanelRow> WithTouchEntries( ImmutableArray<CommandPanelRow> commands )
    {
        if ( !app.TouchRelevant )
        {
            return commands;
        }

        var text = app.UiText.CommandPanel.Touch;
        var settings = app.TouchSettings;
        var gestures = settings.Gestures == true;
        var action = TouchHelpKey.DrawAndButtons;
        if ( settings.FingerDrawing == FingerDrawing.Never )
        {
            action = gestures ? TouchHelpKey.MoveAndButtons : TouchHelpKey.ButtonsOnly;
        }

        var rows = ImmutableArray.CreateBuilder<CommandPanelRow>( );
        Add( TouchHelpKey.OneFinger, text[action] );
        if ( gestures )
        {
            Add( TouchHelpKey.Pinch, text[TouchHelpKey.Zoom] );
            Add( TouchHelpKey.TwoFingerDrag, text[TouchHelpKey.MoveViewOrBoard] );
            Add( TouchHelpKey.LongPress, text[TouchHelpKey.OpenMenu] );
            if ( settings.TwoFingerTapUndo )
            {
                Add( TouchHelpKey.TwoFingerTap, app.Commands.Get( CommandNames.Undo ).Label );
            }

            if ( settings.ThreeFingerTapRedo )
            {
                Add( TouchHelpKey.ThreeFingerTap, app.Commands.Get( CommandNames.Redo ).Label );
            }
        }
        else
        {
            Add( TouchHelpKey.EnableGestures, "" );
        }

        if ( settings.TouchpadPinch )
        {
            Add( TouchHelpKey.TouchpadPinch, text[TouchHelpKey.Zoom] );
        }

        if ( rows.Count > 0 )
        {
            rows.Insert( 0, new( text[TouchHelpKey.Title] ) );
        }

        rows.AddRange( commands );

        return rows.ToImmutable( );

        void Add( TouchHelpKey gesture, string description )
        {
            if ( MatchesTouch( text[gesture], description, text[TouchHelpKey.Title] ) )
            {
                var hint = gesture == TouchHelpKey.EnableGestures;
                rows.Add( new( text[TouchHelpKey.Title], Gesture: hint ? "" : text[gesture], Action: hint ? text[gesture] : description ) );
            }
        }
    }

    private bool MatchesTouch( string gesture, string action, string title )
    {
        var tokens = query.Split( ' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );
        var searchable = string.Join( ' ', gesture, action, title );

        return tokens.All( token => searchable.Contains( token, StringComparison.OrdinalIgnoreCase ) );
    }
}
