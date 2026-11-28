using System.Reflection;
using System.Text.RegularExpressions;

namespace SharpMarker.TestSupport;

/// <summary>
/// How displayed English is spelled: colour, centre and behaviour the British way with -ize endings, and acronyms in capitals. The
/// wording tests of the overlay, Settings and the shared catalogues record what their English areas pass through the transform and
/// check it here. Search keywords and aliases keep other spellings on purpose, so those tests leave them out.
/// </summary>
internal static class EnglishWording
{
    /// <summary>A word that does not continue an identifier, a path, a placeholder or a file extension such as ".pdf".</summary>
    private const string NotAfterIdentifier = @"(?<![\w.\-/{#@$%<])";

    /// <summary>A word that an identifier, a path, a placeholder or a key such as "ui.language" does not continue.</summary>
    private const string NotBeforeIdentifier = @"(?![\w\-/}>]|\.\w)";

    /// <summary>An American spelling, or a British -ise ending where the interface writes -ize, such as "color" or "customise".</summary>
    private static readonly Regex AmericanSpelling = new( NotAfterIdentifier + @"(?i:color|center|behavior|customis|recognis)(?>\w*)" + NotBeforeIdentifier,
        RegexOptions.CultureInvariant );

    /// <summary>Acronyms and binary units as the interface writes them; the same letters in any other case are a defect, such as "Pdf" or "id".</summary>
    private static readonly string[] Acronyms = "CJK CLI DPI GIF GTK HUD ID IME JSON KB KiB MB MiB MP4 OCR PDF PNG RAM RGB SVG UI URL".Split( ' ' );

    private static readonly Regex AcronymWord = new( NotAfterIdentifier + "(?i:" + string.Join( '|', Acronyms ) + ")" + NotBeforeIdentifier,
        RegexOptions.CultureInvariant );

    internal static bool HasAmericanSpelling( string text ) => AmericanSpelling.IsMatch( text );

    internal static bool HasMiswrittenAcronym( string text ) =>
        AcronymWord.Matches( text ).Any( match => !Acronyms.Contains( match.Value, StringComparer.Ordinal ) );

    /// <summary>The texts that break the rule <paramref name="breaks"/> checks, in order, for an assertion message that lists them.</summary>
    internal static string[] Offenders( IEnumerable<string> texts, Func<string, bool> breaks ) => texts
        .Where( breaks )
        .Order( StringComparer.Ordinal )
        .ToArray( );

    /// <summary>The strings that <paramref name="areas"/> pass through their transform when they are built and when each property is read.</summary>
    internal static HashSet<string> Recorded( Func<Func<string, string>, IEnumerable<object>> areas )
    {
        var texts = new HashSet<string>( StringComparer.Ordinal );

        string Record( string value )
        {
            texts.Add( value );

            return value;
        }

        foreach ( var area in areas( Record ) )
        {
            ReadEveryProperty( area );
        }

        return texts;
    }

    /// <summary>Reads each property once, so text that an area transforms when it is read is recorded too.</summary>
    private static void ReadEveryProperty( object area )
    {
        var properties = area.GetType( ).GetProperties( BindingFlags.Public | BindingFlags.Instance );
        foreach ( var property in properties.Where( property => property.GetIndexParameters( ).Length == 0 ) )
        {
            _ = property.GetValue( area );
        }
    }
}
