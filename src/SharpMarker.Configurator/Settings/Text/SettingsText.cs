using System.Collections.Frozen;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>The selected title and description of a Settings section.</summary>
public sealed record SectionText( string Title, string Description );

/// <summary>Typed Settings metadata, keyed by stable configuration identities. Unknown extension identifiers remain verbatim.</summary>
public abstract class SettingsText
{
    public abstract string BackgroundNote { get; }

    public abstract string AttachedServiceRemoval { get; }

    public abstract IReadOnlyDictionary<string, string> CaptionEntries { get; }

    public abstract IReadOnlyDictionary<string, SectionText> SectionEntries { get; }

    public abstract IReadOnlyDictionary<string, SettingText> SettingEntries { get; }

    public abstract IReadOnlyDictionary<string, string> GroupEntries { get; }

    public string Caption( string key ) => CaptionEntries.GetValueOrDefault( key, key );

    public string Title( string section ) => SectionEntries.TryGetValue( section, out var entry ) ? entry.Title : Caption( section );

    public string Description( string section ) => SectionEntries.TryGetValue( section, out var entry ) ? entry.Description : "";

    public SettingText Setting( string section, string key ) =>
        SettingEntries.GetValueOrDefault( section + ConfiguratorFieldNames.Separator + key, new SettingText( "" ) );

}

/// <summary>The English setting captions, descriptions and units, resolved once for each immutable text snapshot.</summary>
public sealed partial class EnglishSettingsText : SettingsText
{
    public EnglishSettingsText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;

        var touch = new EnglishTouchSettingsText( transform );

        BackgroundNote = transform( BackgroundExplanation );
        AttachedServiceRemoval = transform( ServiceRemovalExplanation );

        CaptionEntries = Captions
            .Select( pair => KeyValuePair.Create( pair.Key, transform( pair.Value ) ) )
            .Concat( touch.Captions )
            .ToFrozenDictionary( StringComparer.Ordinal );

        SectionEntries = Sections
            .Select( pair => KeyValuePair.Create( pair.Key, TranslateSection( pair.Key, pair.Value, transform ) ) )
            .Concat( touch.Sections )
            .ToFrozenDictionary( StringComparer.Ordinal );

        SettingEntries = AllSettings( )
            .Select( pair => KeyValuePair.Create( pair.Key, TranslateSetting( pair.Value, transform ) ) )
            .Concat( touch.Settings )
            .Concat( new EnglishMessageSettingsText( transform ).Settings )
            .ToFrozenDictionary( StringComparer.Ordinal );

        GroupEntries = GroupCaptions.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ), StringComparer.Ordinal );
    }

    public override string BackgroundNote { get; }

    public override string AttachedServiceRemoval { get; }

    public override IReadOnlyDictionary<string, string> CaptionEntries { get; }

    public override IReadOnlyDictionary<string, SectionText> SectionEntries { get; }

    public override IReadOnlyDictionary<string, SettingText> SettingEntries { get; }

    public override IReadOnlyDictionary<string, string> GroupEntries { get; }

    private static readonly IReadOnlyDictionary<string, string> GroupCaptions = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        [UiLanguageNames.Section] = "Interface",
        [SettingsGroupIds.Overlay] = "Overlay",
        [SettingsGroupIds.Drawing] = "Drawing",
        [SettingsGroupIds.Output] = "Output",
        [SettingsGroupIds.Shortcuts] = "Shortcuts",
        [SettingsGroupIds.System] = "System",
        [SettingsGroupIds.More] = "More"
    };

    private static SectionText TranslateSection( string section, string description, Func<string, string> transform ) =>
        new( transform( SectionTitles.GetValueOrDefault( section, Captions.GetValueOrDefault( section, section ) ) ), transform( description ) );

    private static SettingText TranslateSetting( SettingText text, Func<string, string> transform ) => text with
    {
        Label = text.Label is { } label ? transform( label ) : null,
        Description = text.Description.Length == 0 ? "" : transform( text.Description ),
        Unit = text.Unit is { } unit ? transform( unit ) : null,
        Keywords = text.Keywords is { } keywords ? transform( keywords ) : null
    };

    private static Dictionary<string, SettingText> AllSettings( )
    {
        var result = new Dictionary<string, SettingText>( Settings, StringComparer.Ordinal );
        var settings = HelpSettings
            .Concat( StatusSettings )
            .Concat( ZoomSettings );
        foreach ( var pair in settings )
        {
            result[TokenNames.Overlay + ConfiguratorFieldNames.Separator + pair.Key] = pair.Value;
        }

        foreach ( var (key, keywords) in Keywords )
        {
            result[key] = result[key] with { Keywords = keywords };
        }

        return result;
    }

    /// <summary>The titles of the sections and pages that take none from the captions.</summary>
    internal static readonly IReadOnlyDictionary<string, string> SectionTitles = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        [SettingsCatalogNames.InputHud] = "Input HUD",
        [ConfiguratorSections.Presets] = "Presets & colours",
        [RenderProfileNames.Section] = "Colour profiles",
        [SettingsCatalogNames.Passthrough] = "Passthrough",
        [SettingNames.Pdf] = "PDF export",
        [ConfiguratorSections.Diagnostics] = "Diagnostics",
        [ConfiguratorSections.WhatsNew] = "What's new"
    };
}
