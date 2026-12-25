using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Diagnostics;
using SharpMarker.TestSupport;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// The wording of the English text the Settings app's catalogues hold, with the text of the Config, Services and Domain catalogues it
/// builds them from, which the overlay and the command line share. Search keywords keep other spellings on purpose, so they are left out.
/// </summary>
public sealed class SettingsEnglishWordingTests
{
    [Fact]
    public void EnglishSettingsTextSpellsColourCentreAndBehaviourTheBritishWay( )
    {
        var offenders = EnglishWording.Offenders( EnglishTexts( ), EnglishWording.HasAmericanSpelling );

        Assert.True( offenders.Length == 0, string.Join( '\n', offenders ) );
    }

    [Fact]
    public void EnglishSettingsTextWritesAcronymsInCapitals( )
    {
        var offenders = EnglishWording.Offenders( EnglishTexts( ), EnglishWording.HasMiswrittenAcronym );

        Assert.True( offenders.Length == 0, string.Join( '\n', offenders ) );
    }

    /// <summary>Every string the English Settings catalogues and the shared catalogues pass through their transform, without search keywords.</summary>
    private static IReadOnlyCollection<string> EnglishTexts( )
    {
        var texts = EnglishWording.Recorded( transform => [.. OwnAreas( transform ), .. SharedAreas( transform )] );

        texts.ExceptWith( Keywords( ) );

        return texts;
    }

    private static object[] OwnAreas( Func<string, string> transform ) =>
    [
        TransformedText.Of( InterfaceText.English, transform ), new EnglishCompanionText( transform ), new EnglishChoiceText( transform ),
        new EnglishSettingsText( transform ), TransformedText.Of( ControlsText.English, transform ),
        TransformedText.Of( BoardsEditorText.English, transform ),
        new EnglishRenderProfilesText( transform ), TransformedText.Of( EditorText.English, transform ),
        TransformedText.Of( SettingsSearchText.English, transform ),
        TransformedText.Of( AboutText.English, transform ), TransformedText.Of( KeybindingsText.English, transform ),
        TransformedText.Of( ToolbarLayoutsText.English, transform ),
        TransformedText.Of( PresetsText.English, transform ), new EnglishDocumentText( transform ), new EnglishBackgroundText( transform ),
        new EnglishPositionPickerText( transform ), TransformedText.Of( DiagnosticsText.English, transform ), new EnglishSettingsStructureText( transform ),
        TransformedText.Of( SavedSessionsText.English, transform )
    ];

    /// <summary>The catalogues of other projects that Settings areas build with their own transform.</summary>
    private static object[] SharedAreas( Func<string, string> transform ) =>
    [
        new EnglishCommandText( transform ), new EnglishDoctorText( transform ), new EnglishColorCaptionsText( transform ),
        new EnglishDragShortcutText( transform )
    ];

    private static IEnumerable<string> Keywords( )
    {
        var drags = new EnglishDragShortcutText( );
        var commands = EnglishCommandText.Instance.Entries.Values.Select( caption => caption.Keywords );
        var settings = new EnglishSettingsText( ).SettingEntries.Values.Select( setting => setting.Keywords ).OfType<string>( );

        return
        [
            InterfaceText.English.SearchKeywords, PresetsText.English.PaletteKeywords, BoardsEditorText.English.GalleryKeywords,
            drags.SuggestKeywords, drags.HintKeywords, .. commands, .. settings
        ];
    }
}
