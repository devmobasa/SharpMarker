using SharpMarker.Config;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Images;
using SharpMarker.Services.Previews;
using SharpMarker.Services.Shortcuts;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>
/// The English of the daemon's other catalogues, and of the Services and Config catalogues that neither the overlay's nor the Settings
/// wording tests build, follows the rule the overlay and Settings follow: colour, centre and behaviour spelled the British way with -ize
/// endings, and acronyms in capitals.
/// </summary>
public sealed class ApplicationEnglishWordingTests
{
    [Fact]
    public void EnglishApplicationTextSpellsColourCentreAndBehaviourTheBritishWay( )
    {
        var offenders = EnglishWording.Offenders( EnglishTexts( ), EnglishWording.HasAmericanSpelling );

        Assert.True( offenders.Length == 0, string.Join( '\n', offenders ) );
    }

    [Fact]
    public void EnglishApplicationTextWritesAcronymsInCapitals( )
    {
        var offenders = EnglishWording.Offenders( EnglishTexts( ), EnglishWording.HasMiswrittenAcronym );

        Assert.True( offenders.Length == 0, string.Join( '\n', offenders ) );
    }

    /// <summary>
    /// What the catalogues pass through their transform, with the captions of those that take none. The report builds the command
    /// catalogue, whose keywords keep the American spellings on purpose, so they are left out.
    /// </summary>
    private static IReadOnlyCollection<string> EnglishTexts( )
    {
        var texts = EnglishWording.Recorded( Areas );
        var wayscriber = new EnglishWayscriberText( );

        texts.UnionWith( Enum.GetValues<WayscriberCaption>( ).Select( wayscriber.Caption ) );
        texts.Add( new EnglishInterfaceFontNoticeText( ).MissingFonts );
        texts.ExceptWith( EnglishCommandText.Instance.Entries.Values.Select( caption => caption.Keywords ) );

        return texts;
    }

    private static object[] Areas( Func<string, string> transform ) =>
    [
        new EnglishTrayText( transform ), new EnglishServiceText( transform ), new EnglishSessionFailureText( transform ),
        new EnglishSettingsWriteText( transform ), new EnglishDoctorText( transform ), new EnglishFileChooserText( transform ),
        new EnglishStylePreviewText( transform ), new EnglishConfigurationChoicesText( transform )
    ];
}
