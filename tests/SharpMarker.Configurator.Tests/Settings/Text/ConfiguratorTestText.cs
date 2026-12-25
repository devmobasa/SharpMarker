using SharpMarker.Config;
using SharpMarker.Services.Previews;
using SharpMarker.TestSupport;

namespace SharpMarker.Configurator.Tests;

internal static class ConfiguratorTestText
{
    private const double Expansion = 0.4;

    internal static ConfiguratorText Pseudo( ) => Create( Transform );

    internal static ConfiguratorText Lengthened( ) => Create( Lengthen );

    internal static ConfiguratorText ForScenario( bool? pseudo, bool lengthened = false )
    {
        if ( pseudo is null )
        {
            return ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) );
        }

        if ( pseudo == true )
        {
            return lengthened ? Lengthened( ) : Pseudo( );
        }

        return ConfiguratorText.English;
    }

    /// <summary>English, with <paramref name="pseudo"/> in place of Chinese, for tests that switch the language.</summary>
    internal static ConfiguratorLanguages SwitchLanguages( ConfiguratorText pseudo ) => new(
        new Dictionary<string, Func<ConfiguratorText>>
        {
            [UiLanguageNames.English] = ( ) => ConfiguratorText.English,
            [UiLanguageNames.SimplifiedChinese] = ( ) => pseudo
        } );

    private static string Lengthen( string value ) => "[!! " + value + new string( '~', ( int ) Math.Ceiling( value.Length * Expansion ) ) + " !!]";

    private static ConfiguratorText Create( Func<string, string> transform ) => new( "qps-ploc", TransformedText.Of( InterfaceText.English, transform ),
        new EnglishCompanionText( transform ),
        new EnglishChoiceText( transform ), new EnglishSettingsText( transform ), new EnglishCommandText( transform ) )
    {
        Controls = TransformedText.Of( ControlsText.English, transform ),
        Boards = TransformedText.Of( BoardsEditorText.English, transform ),
        Profiles = new EnglishRenderProfilesText( transform ),
        Editor = TransformedText.Of( EditorText.English, transform ),
        Search = TransformedText.Of( SettingsSearchText.English, transform ),
        About = TransformedText.Of( AboutText.English, transform ),
        ConfigurationChoices = new EnglishConfigurationChoicesText( transform ),
        Keybindings = TransformedText.Of( KeybindingsText.English, transform ),
        ToolbarLayouts = TransformedText.Of( ToolbarLayoutsText.English, transform ),
        Presets = TransformedText.Of( PresetsText.English, transform ),
        Documents = new EnglishDocumentText( transform ),
        Background = new EnglishBackgroundText( transform ),
        Positions = new EnglishPositionPickerText( transform ),
        Previews = new EnglishStylePreviewText( transform ),
        ChromePreviews = ConfiguratorText.English.ChromePreviews,
        Diagnostics = TransformedText.Of( DiagnosticsText.English, transform ),
        Structure = new EnglishSettingsStructureText( transform ),
        SavedSessions = TransformedText.Of( SavedSessionsText.English, transform ),
        WhatsNew = new EnglishWhatsNewText( transform ),
        CanonicalSearch = ConfiguratorText.English.CanonicalSearch
    };

    private static string Transform( string value ) => "[!! " + value + " !!]";
}
