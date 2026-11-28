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
                if ( index + 1 == template.Length || template[index + 1] is not ('Y' or 'm' or 'd' or 'H' or 'M' or 'S') )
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
        var value = Names( template, name );
        foreach ( var (token, format) in new[] { ("%Y", "yyyy"), ("%m", "MM"), ("%d", "dd"), ("%H", "HH"), ("%M", "mm"), ("%S", "ss") } )
        {
            value = value.Replace( token, now.ToString( format, CultureInfo.InvariantCulture ), StringComparison.Ordinal );
        }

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

    /// <summary>The template with {scene}, {board} and {page} replaced in one pass, so a name that holds one of them is left as it is.</summary>
    private static string Names( string template, CaptureName name )
    {
        var builder = new StringBuilder( template.Length );
        var index = 0;
        while ( index < template.Length )
        {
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
