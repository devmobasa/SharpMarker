using System.Globalization;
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

    public static ConfiguratorText English { get; } = new( UiLanguageNames.English, new EnglishInterfaceText( ), new EnglishCompanionText( ),
        new EnglishChoiceText( ), new EnglishSettingsText( ), new EnglishCommandText( ) )
    {
        Controls = new EnglishControlsText( ),
        Boards = new EnglishBoardsEditorText( ),
        Profiles = new EnglishRenderProfilesText( ),
        Editor = new EnglishEditorText( ),
        Search = new EnglishSettingsSearchText( ),
        About = new EnglishAboutText( ),
        ConfigurationChoices = new EnglishConfigurationChoicesText( ),
        Keybindings = new EnglishKeybindingsText( ),
        ToolbarLayouts = new EnglishToolbarLayoutsText( ),
        Presets = new EnglishPresetsText( ),
        Documents = new EnglishDocumentText( ),
        Background = new EnglishBackgroundText( ),
        Positions = new EnglishPositionPickerText( ),
        Previews = new EnglishStylePreviewText( ),
        ChromePreviews = new EnglishChromePreviewText( ),
        Diagnostics = new EnglishDiagnosticsText( ),
        Structure = new EnglishSettingsStructureText( ),
        SavedSessions = new EnglishSavedSessionsText( ),
        CanonicalSearch = new( new EnglishInterfaceText( ), new EnglishSettingsText( ), new EnglishBoardsEditorText( ),
            new EnglishSettingsSearchText( ), new EnglishPresetsText( ), new EnglishToolbarLayoutsText( ), new EnglishConfigurationChoicesText( ),
            new EnglishStylePreviewText( ), new EnglishDiagnosticsText( ), new EnglishSettingsStructureText( ), new EnglishDragShortcutText( ),
            new EnglishSavedSessionsText( ) )
    };
}

public abstract class InterfaceText
{
    public abstract string InUse { get; }

    public abstract string Dark { get; }

    public abstract string Light { get; }

    public abstract string Auto { get; }

    public abstract string DefaultAccent { get; }

    public abstract string DesktopAccent { get; }

    public abstract string CustomAccent { get; }

    public abstract string Title { get; }

    public abstract string Description { get; }

    public abstract string LanguageLabel { get; }

    public abstract string LanguageDescription { get; }

    public abstract string Automatic { get; }

    public abstract string English { get; }

    public abstract string SimplifiedChinese { get; }

    public abstract string OverrideExplanation { get; }

    public abstract string SearchKeywords { get; }

    /// <summary>Replaces a Linux-only settings page in the Mac preview.</summary>
    public abstract string MacPreviewUnavailable { get; }

    public abstract string ActiveOverride( string language );
}

public sealed class EnglishInterfaceText : InterfaceText
{
    private readonly string _activeOverride;

    public EnglishInterfaceText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        InUse = transform( "in use" );
        Dark = transform( "Dark" );
        Light = transform( "Light" );
        Auto = transform( "Auto" );
        DefaultAccent = transform( "Default" );
        DesktopAccent = transform( "Desktop" );
        CustomAccent = transform( "Colour" );
        Title = transform( "Interface" );
        Description = transform( "The language, theme, accent and motion of the interface." );
        LanguageLabel = transform( "Language / 语言" );
        LanguageDescription = transform( "Automatic follows the system language. Choose English or Simplified Chinese." );
        Automatic = transform( "Automatic (system)" );
        English = UiLanguageNames.EnglishEndonym;
        SimplifiedChinese = UiLanguageNames.SimplifiedChineseEndonym;
        OverrideExplanation = transform( "When the WAYSCRIBER_LANGUAGE environment variable is set, it takes precedence over this choice." );
        SearchKeywords = transform( "language locale english chinese 中文 语言 简体中文" );
        MacPreviewUnavailable = transform( "This Linux integration is unavailable on macOS." );
        _activeOverride = transform( "WAYSCRIBER_LANGUAGE is set to \"{0}\", so the saved choice does not apply while it is set." );
    }

    public override string Title { get; }

    public override string InUse { get; }

    public override string Dark { get; }

    public override string Light { get; }

    public override string Auto { get; }

    public override string DefaultAccent { get; }

    public override string DesktopAccent { get; }

    public override string CustomAccent { get; }

    public override string Description { get; }

    public override string LanguageLabel { get; }

    public override string LanguageDescription { get; }

    public override string Automatic { get; }

    public override string English { get; }

    public override string SimplifiedChinese { get; }

    public override string OverrideExplanation { get; }

    public override string SearchKeywords { get; }

    public override string MacPreviewUnavailable { get; }

    public override string ActiveOverride( string language ) => string.Format( CultureInfo.InvariantCulture, _activeOverride, language );
}
