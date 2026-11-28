using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Interaction.Menus;

namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishCommandPanelText : CommandPanelText
{
    public override string ContinueLabel( string label ) => string.Format( CultureInfo.InvariantCulture, _discoveryTransform( "{0} ›" ), label );

    public override string ColourLabel( string name, string hex ) =>
        string.Format( CultureInfo.InvariantCulture, _discoveryTransform( "{0} · {1}" ), name, hex );

    public override string SettingHint( string footer ) =>
        string.Format( CultureInfo.InvariantCulture, _discoveryTransform( "{0} · {1}" ), footer, ShowSetting );

    public override string Choose => _discoveryTransform( "Choose…" );

    public override string StepKeys => _discoveryTransform( "↑↓ preview · Enter confirm · Backspace back · Escape close" );

    public override string ShowSetting => _discoveryTransform( "Ctrl+, Show in Settings" );

    private static readonly Dictionary<PaletteKind, string> ResultGroupCaptions = new( )
    {
        [PaletteKind.Commands] = "Commands",
        [PaletteKind.Selection] = "Selection",
        [PaletteKind.Boards] = "Boards",
        [PaletteKind.Pages] = "Pages",
        [PaletteKind.Presets] = "Presets",
        [PaletteKind.Stamps] = "Stamps",
        [PaletteKind.Colours] = "Colours",
        [PaletteKind.Sessions] = "Sessions",
        [PaletteKind.TextWeights] = "Text weights",
        [PaletteKind.Fonts] = "Fonts",
        [PaletteKind.Profiles] = "Colour profiles",
        [PaletteKind.Templates] = "Board templates",
        [PaletteKind.Layouts] = "Toolbar layouts",
        [PaletteKind.Themes] = "Interface theme",
        [PaletteKind.ZoomPositions] = "Zoom pill position",
        [PaletteKind.StatusPositions] = "Status bar position",
        [PaletteKind.HudPositions] = "Input HUD position",
        [PaletteKind.Landings] = "Palette landing",
        [PaletteKind.Languages] = "Interface language",
        [PaletteKind.DrawingAreas] = "Drawing area"
    };

    public override string AllResults( int count, string group ) =>
        string.Format( CultureInfo.InvariantCulture, _discoveryTransform( "All {0} {1} ›" ), count, group.ToLowerInvariant( ) );

    public override string NewBoard( string name ) => string.Format( CultureInfo.InvariantCulture, _discoveryTransform( "New board ‘{0}’" ), name );

    public override string NewSession( string name ) => string.Format( CultureInfo.InvariantCulture, _discoveryTransform( "New session ‘{0}’" ), name );

    public override string UseColour( string hex ) => string.Format( CultureInfo.InvariantCulture, _discoveryTransform( "Use {0}" ), hex );

    public override string BoardPage( int board, int page ) =>
        string.Format( CultureInfo.InvariantCulture, _discoveryTransform( "Board {0} · page {1}" ), board, page );

    public override string PageOnBoard( string board, int page, int count ) =>
        string.Format( CultureInfo.InvariantCulture, _discoveryTransform( "{0} · {1}/{2}" ), board, page, count );

    public override string AutomaticLanguage => _discoveryTransform( "Automatic" );

    public override string ThemeName( UiTheme theme ) => _discoveryTransform( theme switch
    {
        UiTheme.Light => "Light",
        UiTheme.Dark => "Dark",
        _ => "Auto"
    } );
}
