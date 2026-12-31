using System.Collections.Immutable;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction.Boards;
using Wayscriber.Interaction.Chrome;
using Wayscriber.Interaction.Commands;
using Wayscriber.Interaction.Localization;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Interaction.Runtime.Host;
using Wayscriber.Interaction.Sessions;
using ProtocolNames = Wayscriber.Interaction.Names.ProtocolNames;

namespace Wayscriber.Interaction.Menus;

/// <summary>
/// The palette's rows besides the commands, what a row previews and what a command's row shows at its end. It reads the state, the fonts and
/// the sessions, and asks the runtime only for the text, the commands and whether one may run; it changes nothing but the update answer
/// the app gives it.
/// </summary>
internal sealed partial class PaletteSource( AppState state, ICommandQueries runtime, StyleCommands styles, SessionPanelContext sessions )
{
    private UiText UiText => runtime.UiText;

    private CommandCatalog Commands => runtime.Commands;

    private Session Session => state.Session;

    private Scene Scene => state.Scene;

    private BoardId ActiveBoard => state.Session.Document.ActiveBoard.Id;

    private Size2 Size => state.Viewport.Size;

    private string CurrentFontFamily => styles.CurrentFontFamily;

    private int SelectionCount => state.Selection.Length;

    private const int RecentPageRowsLimit = 3;

    internal PaletteSources Sources => new( styles.Fonts, state.StyleLibrary.Presets, state.StyleLibrary.Palettes, state.StyleLibrary.PresetSlots,
        PaletteSessions.Of( sessions.Info ), sessions.Availability );

    internal Availability SessionAvailability => sessions.Availability;

    /// <summary>The pages just left, as their usual rows, so each names the board it is on.</summary>
    internal static PaletteResult[] RecentPageRows( ImmutableArray<PaletteResult> entities, IEnumerable<SceneId> recent )
    {
        var pages = entities
            .Where( row => row.Kind == PaletteKind.Pages )
            .ToDictionary( row => ( SceneId ) row.Value! );

        return [.. recent.Where( pages.ContainsKey ).Take( RecentPageRowsLimit ).Select( page => pages[page] )];
    }

    /// <summary>
    /// Whether a palette row's availability depends only on its command and never on its value, so every row of that group shares one
    /// availability check. Value-dependent rows (boards, templates, presets, layouts, sessions, pages) stay per row.
    /// </summary>
    internal static bool IsValueIndependentCommand( string command, object? value ) => command switch
    {
        PaletteCommandNames.Font => value is string,
        PaletteCommandNames.TextWeight => value is int,
        PaletteCommandNames.Colour
            or PaletteCommandNames.Stamp
            or PaletteCommandNames.Profile
            or PaletteCommandNames.Theme
            or PaletteCommandNames.StatusPosition
            or PaletteCommandNames.ZoomPosition
            or PaletteCommandNames.LandingStyle
            or PaletteCommandNames.HudPosition
            or PaletteCommandNames.UseSeveralMonitors
            or CommandNames.OpenInterfaceLanguage => true,
        _ => false
    };

    /// <summary>Whether a row's command may run, asked of the command it stands for.</summary>
    internal Availability RowAvailability( string command, object? value = null ) => RowAvailability( command, value, UiText );

    internal Availability RowAvailability( string command, object? value, UiText text )
    {
        var target = command switch
        {
            PaletteCommandNames.Layout when value is ToolbarLayout layout => LayoutCommand( layout ),
            PaletteCommandNames.Session => CommandNames.OpenSessionPanel,
            PaletteCommandNames.Board => CommandNames.SwitchBoard,
            PaletteCommandNames.Template => CommandNames.NewBoard,
            PaletteCommandNames.Colour => SelectionCount > 0 ? CommandNames.SetSelectionStrokeColor : CommandNames.SetDrawingColor,
            PaletteCommandNames.Preset when value is ToolPreset => SelectionCount == 0 ? CommandNames.ChooseStylePreset : CommandNames.ApplyStylePreset,
            PaletteCommandNames.Font when value is string => CommandNames.SetFontFamily,
            PaletteCommandNames.TextWeight when value is int => CommandNames.SetTextWeight,
            _ => command
        };

        var available = runtime.Availability( target, value, text );
        if ( available.Available && EmptySlotRefusal( target, text ) is { } refusal )
        {
            return new( RefusalReason.NoPreset, refusal );
        }

        return available;
    }

    private string? EmptySlotRefusal( string name, UiText text )
    {
        if ( !PresetSlotCommands.TryParse( name, out var index ) || state.StyleLibrary.PresetSlots[index] is not null )
        {
            return null;
        }

        var number = index + 1;
        if ( name.StartsWith( PresetSlotCommands.ApplyPrefix, StringComparison.Ordinal ) )
        {
            var save = PresetSlotLabels.Binding( Commands, PresetSlotCommands.Save( number ), text.Commands );

            return text.Popup.EmptyPresetHint( number, save );
        }

        return name.StartsWith( PresetSlotCommands.ClearPrefix, StringComparison.Ordinal ) ? text.StyleNotices.PresetIsAlreadyEmpty( number ) : null;
    }

    internal static string LayoutCommand( ToolbarLayout layout ) => layout switch
    {
        ToolbarLayout.Simple => CommandNames.ToolbarLayoutSimple,
        ToolbarLayout.Advanced => CommandNames.ToolbarLayoutAdvanced,
        _ => CommandNames.ToolbarLayoutRegular
    };

    internal ImmutableArray<PaletteResult> Results( )
    {
        var rows = ImmutableArray.CreateBuilder<PaletteResult>( );
        AddBoardResults( rows );
        AddStyleResults( rows );
        AddTextWeightResults( rows );
        AddStampResults( rows );
        AddChromeResults( rows );

        rows.Add( new( PaletteKind.Sessions, sessions.Info.Name, PaletteCommandNames.Session, new CurrentPaletteSession( ) )
        {
            Current = true
        } );

        foreach ( var recent in sessions.Info.Recent.IsDefault ? [] : sessions.Info.Recent )
        {
            if ( recent.Name == sessions.Info.Name )
            {
                continue;
            }

            var available = sessions.Availability;
            if ( recent.Missing )
            {
                available = new( RefusalReason.InvalidValue, UiText.SessionActions.Unavailable );
            }

            rows.Add( new( PaletteKind.Sessions, recent.Name, PaletteCommandNames.Session, recent.Token )
            {
                Availability = available,
                Current = recent.Name == sessions.Info.Name
            } );
        }

        foreach ( var font in styles.Fonts?.Families ?? [] )
        {
            rows.Add( new( PaletteKind.Fonts, font.Name, PaletteCommandNames.Font, font.Name )
            {
                Current = font.Name.Equals( CurrentFontFamily, StringComparison.OrdinalIgnoreCase )
            } );
        }

        return rows.ToImmutable( );
    }

    private void AddBoardResults( ImmutableArray<PaletteResult>.Builder rows )
    {
        var document = Session.Document;
        var currentPages = new List<PaletteResult>( );
        var otherPages = new List<PaletteResult>( );
        var number = 0;
        foreach ( var board in document.ListedBoards( ) )
        {
            number++;
            var pages = document.PagesOf( board.Id ).ToArray( );
            var first = pages.FirstOrDefault( ) ?? Scene.Create( board.Name, board: board.Id );
            rows.Add( new( PaletteKind.Boards, board.Name, PaletteCommandNames.Board, board.Id )
            {
                Current = board.Id == ActiveBoard,
                Aliases = UiText.CommandPanel.BoardPage( number, 1 ) + " Board " + number,
                Availability = runtime.Availability( CommandNames.SwitchBoard, board.Id ),
                Thumbnail = new( first, document.BackdropOf( first ), Size )
            } );

            var target = board.Id == ActiveBoard ? currentPages : otherPages;
            for ( var index = 0; index < pages.Length; index++ )
            {
                target.Add( PageResult( board, number, pages, index ) );
            }
        }

        // Pages of the board shown come first.
        rows.AddRange( currentPages );
        rows.AddRange( otherPages );

        var templates = MenuEntries.For( ProtocolNames.NewBoard, UiText.Menus, definitions: ConfiguredBoards.Definitions( state.Config.Boards ) );
        foreach ( var entry in templates )
        {
            var template = ( Board ) entry.Value!;
            var page = Scene.Create( template.Name, board: template.Id );
            rows.Add( new( PaletteKind.Templates, entry.Label, PaletteCommandNames.Template, template )
            {
                Aliases = template.Name,
                Thumbnail = new( page, Backdrop.Of( template.Look, page.Background ), Size ),
                Availability = runtime.Availability( CommandNames.NewBoard, template )
            } );
        }
    }

    /// <summary>A page's result: its name after its board's, as two boards may both have a "Page 1", found also by the board's name and number.</summary>
    private PaletteResult PageResult( Board board, int number, Scene[] pages, int index )
    {
        var page = pages[index];

        return new( PaletteKind.Pages, page.Name, PaletteCommandNames.Page, page.Id )
        {
            Current = page.Id == Scene.Id,
            Shown = UiText.CommandPanel.PageOnBoard( board.Name, page.Name ),
            Aliases = board.Name + " " + UiText.CommandPanel.BoardPage( number, index + 1 ) + " Board " + number + " page " + (index + 1),
            Thumbnail = new( page, Session.Document.BackdropOf( page ), Size )
        };
    }

    private void AddStyleResults( ImmutableArray<PaletteResult>.Builder rows )
    {
        foreach ( var preset in state.StyleLibrary.Presets )
        {
            rows.Add( new( PaletteKind.Presets, preset.Name, PaletteCommandNames.Preset, preset )
            {
                Current = state.StyleLibrary.ChosenPreset == preset.Id,
                Availability = RowAvailability( PaletteCommandNames.Preset, preset )
            } );
        }

        for ( var index = 0; index < state.StyleLibrary.PresetSlots.Length; index++ )
        {
            var slot = state.StyleLibrary.PresetSlots[index];
            var name = PresetSlotCommands.Apply( index + 1 );
            rows.Add( new( PaletteKind.Presets, Commands.Get( name ).Label, name, slot )
            {
                Availability = RowAvailability( name ),
                Current = IsCurrentSlot( slot )
            } );
        }

        if ( state.StyleLibrary.Palettes.IsEmpty )
        {
            return;
        }

        var palette = state.StyleLibrary.Palettes[state.StyleLibrary.ChosenPalette];
        var current = state.PrimaryShape?.Style.Stroke ?? Session.Tools.StyleFor( Session.Tools.CurrentTool ).Stroke;
        if ( !palette.Colors.Contains( current ) )
        {
            rows.Add( new( PaletteKind.Colours, UiText.CommandPanel.UseColour( current.ToHex( ) ), PaletteCommandNames.Colour, current )
            {
                Current = true
            } );
        }

        for ( var index = 0; index < palette.Colors.Length; index++ )
        {
            var color = palette.Colors[index];
            var hex = color.ToHex( );
            var keyed = index < QuickColorKeys.Commands.Length ? QuickColorKeys.Commands[index] : null;
            var name = keyed is not null ? Commands.Get( keyed ).Label : palette.Name;
            rows.Add( new( PaletteKind.Colours, UiText.CommandPanel.ColourLabel( name, hex ), PaletteCommandNames.Colour, color )
            {
                Current = color == current,
                Aliases = ColourAliases( palette, index, hex ),
                SameAs = keyed
            } );
        }
    }

    private bool IsCurrentSlot( PresetSlot? slot ) => slot is not null && slot.Tool == Session.Tools.CurrentTool &&
        slot.Style == Session.Tools.StyleFor( slot.Tool ) && slot.Text == Session.Tools.Text;

    private string ColourAliases( ColorPalette palette, int index, string hex )
    {
        var english = index < QuickColorKeys.Commands.Length ? Commands.Get( QuickColorKeys.Commands[index] ).Specification.Label : "";

        return string.Join( ' ', palette.Name, hex, english );
    }

    private PalettePreview TextPropertyPreview( string property, PropertyValue value )
    {
        if ( styles.Formatting.HasEditor )
        {
            return new( ) { TextProperty = (property, value) };
        }

        var text = Session.Tools.Text;
        var changed = value is PropertyValue.Text family ? text with { Family = family.Value } : TextFormatting.WithProperty( text, property, value );
        var tools = Session.Tools with { Text = changed ?? text };
        var scene = SceneEdits.Transform( Scene, state.Selection, shape => WithProperty( shape, property, value ) ).Value;

        return DrawingPreview( scene, tools ) with { TextProperty = (property, value) };
    }

    private void AddTextWeightResults( ImmutableArray<PaletteResult>.Builder rows )
    {
        var current = styles.Formatting.Current;
        var weights = state.ShapeContext.TextLayout.DistinctTextWeights( current, out var selected );
        foreach ( var weight in weights )
        {
            var label = UiText.CommandPanel.WeightName( weight );
            rows.Add( new( PaletteKind.TextWeights, label, PaletteCommandNames.TextWeight, weight )
            {
                Current = weight == selected,
                Detail = weight.ToString( System.Globalization.CultureInfo.InvariantCulture ),
                Decoration = new TextWeightVisual( current.Family, weight )
            } );
        }
    }
}
