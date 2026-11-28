using System.Reflection;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The overlay's English follows the rule Settings follows: colour, centre and behaviour spelled the British way with -ize endings, and
/// acronyms in capitals. The text includes what the overlay shows from the shared catalogues: command labels, configuration notices and
/// Domain captions. Command keywords keep the American spellings on purpose, so they are left out.
/// </summary>
public sealed class OverlayEnglishWordingTests
{
    [Fact]
    public void EnglishOverlayTextSpellsColourCentreAndBehaviourTheBritishWay( )
    {
        var offenders = EnglishWording.Offenders( EnglishTexts( ), EnglishWording.HasAmericanSpelling );

        Assert.True( offenders.Length == 0, string.Join( '\n', offenders ) );
    }

    [Fact]
    public void EnglishOverlayTextWritesAcronymsInCapitals( )
    {
        var offenders = EnglishWording.Offenders( EnglishTexts( ), EnglishWording.HasMiswrittenAcronym );

        Assert.True( offenders.Length == 0, string.Join( '\n', offenders ) );
    }

    /// <summary>Every string the English overlay areas pass through their transform, without the command keywords.</summary>
    private static IReadOnlyCollection<string> EnglishTexts( )
    {
        var texts = EnglishWording.Recorded( transform => Areas( PseudoLocale.Transformed( UiLanguageNames.English, transform ) ) );

        texts.ExceptWith( CommandKeywords( ) );

        return texts;
    }

    /// <summary>Each area <paramref name="text"/> holds, the command and panel catalogues included.</summary>
    private static IEnumerable<object> Areas( UiText text ) => typeof( UiText )
        .GetProperties( BindingFlags.Public | BindingFlags.Instance )
        .Where( property => property.PropertyType != typeof( string ) )
        .Select( property => property.GetValue( text )! );

    private static IEnumerable<string> CommandKeywords( ) => EnglishCommandText.Instance.Entries.Values.Select( caption => caption.Keywords );
}
