using System.Globalization;
using System.Text;
using SharpMarker.Config;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Capture;

/// <summary>The file-name formatter shared by capture delivery and the Settings example.</summary>
public static class CaptureFilename
{
    private static readonly string[] Tokens = ["{scene}", "{board}", "{page}"];

    private static readonly char[] InvalidNameCharacters = Path.GetInvalidFileNameChars( );

    /// <summary>The first unsupported placeholder, for a live example without changing how existing templates save.</summary>
    public static string? UnknownPlaceholder( string template )
    {
        for ( var index = 0; index < template.Length; index++ )
        {
            if ( template[index] == '{' )
            {
                var end = template.IndexOf( '}', index );
                var token = end < 0 ? template[index..] : template[index..(end + 1)];
                if ( !Tokens.Contains( token, StringComparer.Ordinal ) )
                {
                    return token;
                }

                index += token.Length - 1;
            }
            else if ( template[index] == '%' )
            {
                if ( index + 1 == template.Length || DateFormat( template[index + 1] ) is null )
                {
                    return template.Substring( index, Math.Min( 2, template.Length - index ) );
                }

                index++;
            }
            else if ( template[index] == '}' )
            {
                return "}";
            }
        }

        return null;
    }

    public static string Format( string template, CaptureName name, DateTimeOffset now )
    {
        var value = Expand( template, name, now );

        value = new string( value
            .Select( character => char.IsControl( character ) || character == '\\' || InvalidNameCharacters.Contains( character ) ? '_' : character )
            .ToArray( ) );
        value = Fit( OperatingSystem.IsWindows( ) ? WindowsName( value ) : value );

        return string.IsNullOrWhiteSpace( value ) || value is ConfigTokens.StorageNames.CurrentDirectory or StorageNames.ParentDirectory ? "screenshot" : value;
    }

    private static string WindowsName( string value )
    {
        value = value.TrimEnd( ' ', '.' );
        var stem = value.Split( '.', 2 )[0].TrimEnd( ' ' ).ToUpperInvariant( );
        var numberedDevice = stem is ['C', 'O', 'M', >= '1' and <= '9' or '¹' or '²' or '³'] or
            ['L', 'P', 'T', >= '1' and <= '9' or '¹' or '²' or '³'];

        return numberedDevice || stem is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$" ? "_" + value : value;
    }

    /// <summary>The most a name takes, in UTF-8 bytes, leaving room in the 255 of a file name for a collision number and the extension.</summary>
    private const int NameBytes = 180;

    /// <summary>A name cut to <see cref="NameBytes"/> between whole characters, as a name in another script takes two or more bytes a character.</summary>
    private static string Fit( string value )
    {
        var length = 0;
        var bytes = 0;
        foreach ( var rune in value.EnumerateRunes( ) )
        {
            bytes += rune.Utf8SequenceLength;
            if ( bytes > NameBytes )
            {
                break;
            }

            length += rune.Utf16SequenceLength;
        }

        return value[..length];
    }

    private static string? DateFormat( char token ) => token switch
    {
        'Y' => "yyyy",
        'm' => "MM",
        'd' => "dd",
        'H' => "HH",
        'M' => "mm",
        'S' => "ss",
        _ => null
    };

    /// <summary>Expand tokens in the original template only. Inserted names are literal.</summary>
    private static string Expand( string template, CaptureName name, DateTimeOffset now )
    {
        var builder = new StringBuilder( template.Length );
        var index = 0;
        while ( index < template.Length )
        {
            if ( template[index] == '%' && index + 1 < template.Length && DateFormat( template[index + 1] ) is { } format )
            {
                builder.Append( now.ToString( format, CultureInfo.InvariantCulture ) );
                index += 2;

                continue;
            }

            var token = Array.FindIndex( Tokens, token => template
                .AsSpan( index )
                .StartsWith( token, StringComparison.Ordinal ) );

            if ( token < 0 )
            {
                builder.Append( template[index] );
                index++;

                continue;
            }

            builder.Append( token switch
            {
                0 => name.Scene,
                1 => name.Board,
                _ => name.Page
            } );

            index += Tokens[token].Length;
        }

        return builder.ToString( );
    }
}
