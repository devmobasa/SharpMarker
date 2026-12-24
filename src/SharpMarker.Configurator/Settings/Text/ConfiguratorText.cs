using SharpMarker.Config;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator;

/// <summary>The companion's immutable language snapshot, selected at startup and after a complete successful Save.</summary>
public sealed record ConfiguratorText(
    string Language, InterfaceText Interface, CompanionText Companion, ChoiceText Choices, SettingsText Settings, CommandText Commands )
{
    public required ControlsText Controls { get; init; }

    public required BoardsEditorText Boards { get; init; }

    public required RenderProfilesText Profiles { get; init; }

    public required EditorText Editor { get; init; }

    public required SettingsSearchText Search { get; init; }

    public required AboutText About { get; init; }

    public required ConfigurationChoicesText ConfigurationChoices { get; init; }

    public required KeybindingsText Keybindings { get; init; }

    public required ToolbarLayoutsText ToolbarLayouts { get; init; }

    public required PresetsText Presets { get; init; }

    public required DocumentText Documents { get; init; }

    public required BackgroundText Background { get; init; }

    public required PositionPickerText Positions { get; init; }

    public required ChromePreviewText ChromePreviews { get; init; }

    public required StylePreviewText Previews { get; init; }

    public required DiagnosticsText Diagnostics { get; init; }

    public required SettingsStructureText Structure { get; init; }

    public required SavedSessionsText SavedSessions { get; init; }

    internal WhatsNewText WhatsNew { get; init; } = new EnglishWhatsNewText( );

    public required SettingsSearchMetadata CanonicalSearch { get; init; }

    public static ConfiguratorText English { get; } = new( UiLanguageNames.English, InterfaceText.English, new EnglishCompanionText( ),
        new EnglishChoiceText( ), new EnglishSettingsText( ), new EnglishCommandText( ) )
    {
        Controls = ControlsText.English,
        Boards = BoardsEditorText.English,
        Profiles = new EnglishRenderProfilesText( ),
        Editor = EditorText.English,
        Search = SettingsSearchText.English,
        About = AboutText.English,
        ConfigurationChoices = new EnglishConfigurationChoicesText( ),
        Keybindings = KeybindingsText.English,
        ToolbarLayouts = ToolbarLayoutsText.English,
        Presets = PresetsText.English,
        Documents = new EnglishDocumentText( ),
        Background = new EnglishBackgroundText( ),
        Positions = new EnglishPositionPickerText( ),
        Previews = new EnglishStylePreviewText( ),
        ChromePreviews = new EnglishChromePreviewText( ),
        Diagnostics = DiagnosticsText.English,
        Structure = new EnglishSettingsStructureText( ),
        SavedSessions = SavedSessionsText.English,
        CanonicalSearch = new( InterfaceText.English, new EnglishSettingsText( ), BoardsEditorText.English,
            SettingsSearchText.English, PresetsText.English, ToolbarLayoutsText.English, new EnglishConfigurationChoicesText( ),
            new EnglishStylePreviewText( ), DiagnosticsText.English, new EnglishSettingsStructureText( ), new EnglishDragShortcutText( ),
            SavedSessionsText.English )
    };
}
