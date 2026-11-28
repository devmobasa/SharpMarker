using System.Diagnostics.CodeAnalysis;

namespace SharpMarker.Config;

/// <summary>
/// The one hex grammar of every colour setting: <c>#</c> and 3, 6 or 8 hexadecimal digits in either case, as <c>#rgb</c>, <c>#rrggbb</c>
/// or <c>#rrggbbaa</c>. Domain's <c>Rgba.TryParseHex</c>, which configuration does not reference, reads each of these forms.
/// </summary>
public static class HexColors
{
    private const char Prefix = '#';

    private const int ShortLength = 4;

    private const int OpaqueLength = 7;

    private const int AlphaLength = 9;

    private const string Digits = "0123456789abcdefABCDEF";

    public static bool IsValid( [NotNullWhen( true )] string? text ) =>
        text is { Length: ShortLength or OpaqueLength or AlphaLength } && text[0] == Prefix && IsHex( text );

    /// <summary>A colour without an alpha pair: <c>#rgb</c> or <c>#rrggbb</c>.</summary>
    public static bool IsOpaque( string? text ) => IsValid( text ) && text.Length != AlphaLength;

    /// <summary>The colour as the settings keep it, trimmed and in lowercase, or none when the text is not a colour.</summary>
    public static string? Normalize( string? text )
    {
        var trimmed = text?.Trim( );
        if ( !IsValid( trimmed ) )
        {
            return null;
        }

        return trimmed.ToLowerInvariant( );
    }

    private static bool IsHex( string text ) => text
        .AsSpan( 1 )
        .IndexOfAnyExcept( Digits ) < 0;
}
