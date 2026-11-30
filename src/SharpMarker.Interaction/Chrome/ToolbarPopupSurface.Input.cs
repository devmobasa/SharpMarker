using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using DomainTokens = global::SharpMarker.Domain;
using FontNames = SharpMarker.Domain.FontNames;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Chrome;

internal sealed partial class ToolbarPopupSurface
{
    /// <summary>A row's label is already visible, so only a hint that adds to it, such as why the row is unavailable, is a tooltip.</summary>
    protected override string? TooltipText( Widget widget ) => widget.Hint is { } hint && hint != widget.Label ? hint : null;

    /// <summary>Beside the hovered row, at the popup's right edge, so the tooltip covers neither that row nor the next.</summary>
    protected override Rect2 TooltipAnchor( string owner )
    {
        var row = Layout.Find( owner )
                      ?.Bounds ??
                  Bounds;

        return new( Bounds.Right + 4, row.Top - 8, Bounds.Right + 4, row.Top - 8 );
    }

    protected override Size2 TooltipSize( string text ) =>
        new( MathF.Ceiling( App.ShapeContext.TextLayout.Layout( text, new( FontNames.Sans, 12 ), null, App.UiText.Language )
                 .Size.Width ) +
             24, 28 );

    private void Refresh( )
    {
        var rows = new System.Collections.Generic.List<Widget>( );
        if ( _pane.StartsWith( ToolbarSurface.SlotMenuPrefix, StringComparison.Ordinal ) )
        {
            AddSlotActions( rows );
            ArrangeRows( rows );

            return;
        }

        if ( _standalone )
        {
            rows.Add( new SectionHeader( WidgetIds.Title ) { Label = PaneTitle( _pane ) } );
        }
        else
        {
            rows.Add( new Button( WidgetIds.Back, WidgetCommands.PaneOverflow )
            {
                Label = _pane switch
                {
                    TokenNames.Overflow => App.UiText.Popup.More,
                    TokenNames.Customize => App.UiText.Popup.CustomizeBack,
                    _ => "‹ " + PaneCaption( _pane )
                }
            } );
        }

        if ( TryAddStandaloneRows( rows ) )
        {
            ArrangeRows( rows );

            return;
        }

        switch ( _pane )
        {
            case StatusBarNames.Pane:
                AddStatusBarRows( rows );

                break;
            case TokenNames.Style:
                AddStyleRows( rows );

                break;
            case TokenNames.Overflow:
                AddOverflowRows( rows );

                break;
            case TokenNames.Layout:
                AddCommands( rows, CommandNames.ToolbarLayoutSimple, CommandNames.ToolbarLayoutRegular, CommandNames.ToolbarLayoutAdvanced );

                break;
            case TokenNames.Shapes:
                AddShapeRows( rows, ToolbarSurface.ShapeCommands[..^ToolbarSurface.InsertCommands] );
                rows.Add( new Separator( WidgetIds.Inserts ) );
                AddShapeRows( rows, ToolbarSurface.ShapeCommands[^ToolbarSurface.InsertCommands..] );

                break;
            case TokenNames.Settings:
                AddSettingsRows( rows );

                break;
            case TokenNames.Session:
                var count = App.Session.Document.Scenes.Length;
                rows.Add( new Tooltip( WidgetIds.SessionInfo, App.UiText.Popup.PageCount( App.Scene.Name, count ) ) );
                AddCommands( rows, CommandNames.OpenSessionPanel, CommandNames.SaveSession, CommandNames.ToggleSceneList, CommandNames.OpenConfigurator );
                rows.Add(
                    new Toggle( WidgetIds.Save, WidgetCommands.SessionSave,
                         App.Config.Session.Save )
                    { Label = App.UiText.Popup.SaveSession, Look = WidgetLook.Check } );

                rows.Add( new Toggle( WidgetIds.Restore, WidgetCommands.SessionRestore, App.Config.Session.RestoreOnStart )
                {
                    Label = App.UiText.Popup.RestoreSessionAtStart,
                    Look = WidgetLook.Check
                } );

                break;
            case TokenNames.Presets:
                AddSlotRows( rows );
                foreach ( var preset in App.Presets )
                {
                    rows.Add( new Toggle( preset.Id.ToString( ), WidgetCommands.Preset + preset.Id, App.ChosenPreset == preset.Id ) { Label = preset.Name } );
                }

                AddCommands( rows, CommandNames.ApplyStylePreset, CommandNames.SaveStylePreset );

                break;
            case TokenNames.Palette:
                for ( var index = 0; index < App.Palettes.Length; index++ )
                {
                    rows.Add( new Toggle( WidgetIds.Palette + index, WidgetCommands.Palette + index, App.ChosenPalette == index )
                    {
                        Label = App.Palettes[index].Name
                    } );
                }

                AddCommands( rows, CommandNames.SavePalette );

                break;
            case TokenNames.Customize:
                AddCustomizeRows( rows );

                break;
            case TokenNames.Tools:
            case TokenNames.Background:
            case TokenNames.Canvas:
                if ( _pane == TokenNames.Canvas )
                {
                    AddStepRows( rows );
                }

                var menu = _pane switch
                {
                    TokenNames.Tools => "tool",
                    TokenNames.Background => "background",
                    _ => "root"
                };

                foreach ( var entry in MenuEntries.For( menu, App.UiText.Menus, App.Session.Document ) )
                {
                    if ( entry is { Command: CommandNames.SwitchBoard, Value: BoardId board } )
                    {
                        rows.Add( new Toggle( WidgetIds.Board + board, WidgetCommands.Board + board, board == App.Session.Document.ActiveBoard.Id )
                        {
                            Label = entry.Label
                        } );
                    }
                    else if ( entry.Command is { } command )
                    {
                        AddCommands( rows, command );
                    }
                    else if ( entry.Pane is not null )
                    {
                        rows.Add( new Button( entry.Pane!, WidgetCommands.Canvas + entry.Pane ) { Label = entry.Label } );
                    }
                }

                break;
            default:
                throw new ArgumentException( "Unknown toolbar pane: " + _pane, nameof( _pane ) );
        }

        ArrangeRows( rows );
    }

    private void AddStyleRows( System.Collections.Generic.List<Widget> rows )
    {
        var controls = ToolbarStyles
            .Create( App )
            .Children.ToArray( );

        // Consecutive segments are one choice, so they share a row as they do on the toolbar; spacers only separate those groups.
        var group = new System.Collections.Generic.List<Widget>( );

        void Flush( )
        {
            if ( group.Count > 1 )
            {
                // Spread across the popup's width with their labels, which the narrow output has room for and icons do not explain.
                rows.Add( new Row( group[0].Id + WidgetIds.Group, [.. group.Select( item => item with { IconKey = null } )] ) );
            }
            else if ( group.Count == 1 )
            {
                rows.Add( group[0] with { IconKey = null } );
            }

            group.Clear( );
        }

        foreach ( var item in controls.Where( item => item is not Swatch && !IsNoteColor( item ) ) )
        {
            if ( item.Look == WidgetLook.Segment )
            {
                group.Add( item );

                continue;
            }

            Flush( );
            if ( item is Spacer )
            {
                continue;
            }

            // A pane row has room for the slider's label above its track, which the compact toolbar slider leaves to its tooltip.
            rows.Add( item is Slider slider
                ?
                new Row( item.Id + WidgetIds.Row, [slider with { Compact = false, PreferredWidth = 132 }] ) { FitContent = true }
                : item.Id is TokenNames.Picker or WidgetIds.FillColor
                    ? new Row( item.Id + WidgetIds.Row, [item] ) { FitContent = true }
                    : item with { IconKey = null } );
        }

        Flush( );
        var notes = controls
            .Where( IsNoteColor )
            .ToArray( );

        if ( notes.Length > 0 )
        {
            rows.Add( new Row( WidgetIds.NoteColors, [.. notes] ) { FitContent = true } );
        }

        var colors = controls
            .OfType<Swatch>( )
            .ToArray( );

        if ( colors.Length > 0 )
        {
            rows.Add( new Row( WidgetIds.Colors, [.. colors] ) { FitContent = true } );
        }
    }

    /// <summary>A note colour chip, or the Note color button that leads them.</summary>
    private static bool IsNoteColor( Widget item ) => item switch
    {
        Button { Command: WidgetCommands.ToolbarNoteColor } => true,
        Toggle toggle => toggle.Command.StartsWith( StyleCommands.NoteColorPrefix, StringComparison.Ordinal ),
        _ => false
    };

    private void ArrangeRows( System.Collections.Generic.List<Widget> rows )
    {
        _lastChrome = ChromeBasis;
        _lastStatusOptions = App.StatusBarOptions;
        _lastPresetToasts = App.PresetToasts;
        _lastHudPlace = App.InputHudPosition;
        _lastSize = App.Viewport.Size;
        _lastCommands = App.Commands;
        _lastSession = App.Session;
        _lastSelection = App.Selection;
        _lastTyped = App.TypedShape;
        _lastPreview = App.PreviewTools;
        _lastEraser = App.Eraser;
        _lastNote = (App.StickyNoteArmed, App.NextNoteColor);
        _lastPresentation = (App.PresentationMode, App.SpotlightMagnification, App.ClickRadius, App.Viewport.Frozen is not null);
        _lastPalettes = App.Palettes;
        _lastLocked = App.ToolLocked;
        _lastScale = CoordinateScale;
        _lastStepToolbar = App.Toolbar;
        _lastStepDrawing = App.Config.Drawing;
        var free = SurfaceCoordinates.Scale( App.FreeArea, 1 / CoordinateScale );
        var anchor = SurfaceCoordinates.Scale( _anchor, 1 / CoordinateScale );
        var rowHeight = _pane == TokenNames.Style ? 48 : 28;
        var visible = Math.Max( 1, ( int ) ((free.Height - FooterHeight) / rowHeight) );
        var width = MathF.Min( PaneWidth( ), free.Width );
        var height = MathF.Min( free.Height, Math.Min( visible, rows.Count ) * rowHeight + FooterHeight );
        var (x, y) = Place( Math.Clamp( anchor.Left, free.Left, free.Right - width ), Math.Clamp( MenuTop( anchor, height ), free.Top, free.Bottom - height ) );

        // A change made in the pane rebuilds it in place, at the same scroll position; another pane starts at its top.
        var offset = _arrangedPane == _pane ? Math.Clamp( ListOffset, 0, Math.Max( 0, rows.Count - visible ) ) : 0;
        _arrangedPane = _pane;
        _rows = [.. rows.Select( row => row.Id )];
        Arrange( new Widgets.List( WidgetIds.Popup, [.. rows], offset, visible ), new( x, y, x + width, y + height ) );
    }

    /// <summary>A menu opens below what opened it; the replay bar's open above the bar, as they would cover its timeline.</summary>
    private float MenuTop( Rect2 anchor, float height )
    {
        if ( ChromeMenuNames.IsReplayPane( _pane ) )
        {
            return anchor.Top - 8 - height;
        }

        return anchor.Bottom + 8;
    }

    /// <summary>
    /// More's rows, in groups: what a narrow toolbar dropped, the toolbar itself, the panes, then the app. Commands already on the toolbar
    /// are not repeated here.
    /// </summary>
    private void AddOverflowRows( System.Collections.Generic.List<Widget> rows )
    {
        var dropped = new[] { CommandNames.Undo, CommandNames.Redo, CommandNames.CaptureClipboardRegion, CommandNames.ToggleHighlightPointer }
            .Where( name => !App.ToolbarShows( name ) )
            .ToArray( );

        if ( dropped.Length > 0 )
        {
            AddCommands( rows, dropped );
            rows.Add( new Separator( WidgetIds.Dropped ) );
        }

        AddCommands( rows, CommandNames.CycleToolbarDisplay, CommandNames.ResetToolbarPosition );
        AddPanes( rows, "layout", "customize", "presets", "palette" );
        rows.Add( new Separator( WidgetIds.Panes ) );
        AddPanes( rows, "tools", "canvas", "session", "settings" );
        rows.Add( new Separator( WidgetIds.App ) );
        AddCommands( rows, CommandNames.ToggleHelp, CommandNames.OpenAbout, CommandNames.OpenCommandPalette );

        // The destructive command sits last, beside Exit, where the pointer does not land when the menu opens.
        rows.Add( new Separator( WidgetIds.Destructive ) );
        AddCommands( rows, CommandNames.ClearCanvas, CommandNames.Exit );
    }

    private void AddPanes( System.Collections.Generic.List<Widget> rows, params string[] panes )
    {
        foreach ( var pane in panes )
        {
            rows.Add( new Button( pane, WidgetCommands.Pane + pane ) { Label = PaneCaption( pane ) + "…" } );
        }
    }

    /// <summary>A row names its command, but the palette's says what it is for, to someone who does not know what a palette is.</summary>
    private string RowLabel( CommandDef command ) => command.Name == CommandNames.OpenCommandPalette ? App.UiText.Menus.SearchAllCommands : command.Label;

    /// <summary>The Shapes fly-out's rows carry each tool's icon, so the list can be scanned.</summary>
    private void AddShapeRows( System.Collections.Generic.List<Widget> rows, string[] names )
    {
        var shapes = new System.Collections.Generic.List<Widget>( );
        AddCommands( shapes, names );
        rows.AddRange( shapes.Zip( names, ( row, name ) => row with { Look = WidgetLook.IconRow, IconKey = ToolbarItems.Icon( name ) } ) );
    }

    private void AddCommands( System.Collections.Generic.List<Widget> rows, params string[] names )
    {
        foreach ( var name in names )
        {
            var command = App.Commands.Get( name );
            var availability = App.Availability( name );
            rows.Add( new Toggle( command.Id.Value, name, App.IsChecked( name ) )
            {
                Label = name.StartsWith( ProtocolNames.ProtocolNamesToolbarLayout, StringComparison.Ordinal )
                    ? name[ProtocolNames.ProtocolNamesToolbarLayout.Length..] switch
                    {
                        TokenNames.Simple => App.UiText.Popup.Simple,
                        TokenNames.Regular => App.UiText.Popup.Regular,
                        _ => App.UiText.Popup.Advanced
                    }
                    : RowLabel( command ),
                Destructive = name == CommandNames.ClearCanvas,
                Shortcut = string.Join( " / ", App
                    .Commands.Bindings( command.Id )
                    .Select( chord => chord.Display ) ),
                Enabled = availability.Available,
                Hint = availability.Text
            } );
        }
    }
}
