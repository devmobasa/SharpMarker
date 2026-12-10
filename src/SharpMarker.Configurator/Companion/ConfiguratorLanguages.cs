using SharpMarker.Config;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator;

/// <summary>
/// Resolves complete companion catalogues at startup and after a complete successful Save. Each language's catalogue is built once, when it is
/// first resolved: a catalogue is immutable, and every complete save resolves the saved language again only to compare it.
/// </summary>
internal sealed class ConfiguratorLanguages( IReadOnlyDictionary<string, Func<ConfiguratorText>> catalogues )
{
    private readonly Dictionary<string, Lazy<ConfiguratorText>> _built =
        catalogues.ToDictionary( pair => pair.Key, pair => new Lazy<ConfiguratorText>( pair.Value ) );

    internal static ConfiguratorLanguages Shipped { get; } = new(
        new Dictionary<string, Func<ConfiguratorText>>
        {
            [UiLanguageNames.English] = CreateEnglish,
            [UiLanguageNames.SimplifiedChinese] = CreateSimplifiedChinese
        } );

    internal bool Contains( string language ) => catalogues.ContainsKey( language );

    internal ConfiguratorText Resolve( string setting, UiLanguageEnvironment environment )
    {
        var resolution = UiLanguages.Resolve( setting, environment, catalogues.Keys.ToArray( ) );
        if ( resolution.Diagnostic is { } diagnostic )
        {
            Console.Error.WriteLine( diagnostic );
        }

        return _built[resolution.Language].Value;
    }

    private static ConfiguratorText CreateEnglish( ) => ConfiguratorText.English;

    private static ConfiguratorText CreateSimplifiedChinese( ) => new( UiLanguageNames.SimplifiedChinese,
        new SimplifiedChineseInterfaceText( ), new SimplifiedChineseCompanionText( ), new SimplifiedChineseChoiceText( ),
        new SimplifiedChineseSettingsText( ), new SimplifiedChineseCommandText( ) )
    {
        Controls = new SimplifiedChineseControlsText( ),
        Boards = new SimplifiedChineseBoardsEditorText( ),
        Profiles = new SimplifiedChineseRenderProfilesText( ),
        Editor = new SimplifiedChineseEditorText( ),
        Search = new SimplifiedChineseSettingsSearchText( ),
        About = new SimplifiedChineseAboutText( ),
        ConfigurationChoices = new SimplifiedChineseConfigurationChoicesText( ),
        Keybindings = new SimplifiedChineseKeybindingsText( ),
        ToolbarLayouts = new SimplifiedChineseToolbarLayoutsText( ),
        Presets = new SimplifiedChinesePresetsText( ),
        Documents = new SimplifiedChineseDocumentText( new SimplifiedChineseConfigurationNoticesText( ) ),
        Background = new SimplifiedChineseBackgroundText( ),
        Positions = new SimplifiedChinesePositionPickerText( ),
        Previews = new SimplifiedChineseStylePreviewText( ),
        ChromePreviews = new SimplifiedChineseChromePreviewText( ),
        Diagnostics = new SimplifiedChineseDiagnosticsText( ),
        Structure = new SimplifiedChineseSettingsStructureText( ),
        SavedSessions = new SimplifiedChineseSavedSessionsText( ),
        WhatsNew = new SimplifiedChineseWhatsNewText( ),
        CanonicalSearch = CreateEnglish( ).CanonicalSearch
    };
}
