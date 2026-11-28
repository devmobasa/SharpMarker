using System.Globalization;
using System.Numerics;

namespace SharpMarker.Domain.Kinds;

/// <summary>Plain characters shared by the editor, checklist commands, paste and Markdown export; no document metadata.</summary>
public static class TextListMarkers
{
    public const string Bullet = "• ";

    public const string Unchecked = "☐ ";

    public const string Checked = "☑ ";

    public const string Dash = "- ";

    public const string Star = "* ";

    public const string NumberSuffix = ". ";

    public const string EmptyBox = "[ ] ";

    public const string TickedBox = "[x] ";

    public const string UpperTickedBox = "[X] ";

    public static int LeadingSpaces( string line )
    {
        var count = 0;
        while ( count < line.Length && line[count] == ' ' )
        {
            count++;
        }

        return count;
    }

    public static bool HasBox( string line )
    {
        var body = line.AsSpan( LeadingSpaces( line ) );

        return body.StartsWith( Unchecked ) || body.StartsWith( Checked );
    }

    /// <summary>The marker width excludes leading spaces; only decimal ASCII digits are ordered markers.</summary>
    public static int Width( string line )
    {
        var body = line.AsSpan( LeadingSpaces( line ) );
        if ( body.StartsWith( Bullet ) || body.StartsWith( Unchecked ) || body.StartsWith( Checked ) )
        {
            return Bullet.Length;
        }

        var digits = 0;
        while ( digits < body.Length && char.IsAsciiDigit( body[digits] ) )
        {
            digits++;
        }

        return digits > 0 && body[digits..].StartsWith( NumberSuffix ) ? digits + NumberSuffix.Length : 0;
    }

    public static string Next( string line )
    {
        var spaces = LeadingSpaces( line );
        var body = line[spaces..];
        if ( HasBox( line ) )
        {
            return line[..spaces] + Unchecked;
        }

        if ( body.StartsWith( Bullet, StringComparison.Ordinal ) )
        {
            return line[..spaces] + Bullet;
        }

        var digits = Width( line ) - NumberSuffix.Length;
        var number = BigInteger.Parse( body.AsSpan( 0, digits ), CultureInfo.InvariantCulture );

        return line[..spaces] + (number + 1).ToString( CultureInfo.InvariantCulture ) + NumberSuffix;
    }

    /// <summary>Reads a complete typed prefix, including its final space; prose and ordered markers are left alone.</summary>
    public static string? ConvertedPrefix( string line )
    {
        var spaces = LeadingSpaces( line );
        var body = line[spaces..];
        if ( body is Dash or Star )
        {
            return line[..spaces] + Bullet;
        }

        if ( body.StartsWith( Dash, StringComparison.Ordinal ) || body.StartsWith( Bullet, StringComparison.Ordinal ) )
        {
            body = body[Bullet.Length..];
        }

        var box = body switch
        {
            EmptyBox => Unchecked,
            TickedBox or UpperTickedBox => Checked,
            _ => null
        };

        return box is null ? null : line[..spaces] + box;
    }

    public static string ToggleLine( string line )
    {
        var spaces = LeadingSpaces( line );
        if ( HasBox( line ) )
        {
            var marker = line[spaces] == Unchecked[0] ? Checked : Unchecked;

            return line[..spaces] + marker + line[(spaces + Unchecked.Length)..];
        }

        return line[..spaces] + Unchecked + line[spaces..];
    }

    public static string ToggleShape( string text )
    {
        var lines = text.Split( '\n' );
        var boxes = lines
            .Where( HasBox )
            .ToArray( );

        var untick = boxes.Length > 0 && boxes.All( line => line[LeadingSpaces( line )] == Checked[0] );
        for ( var index = 0; index < lines.Length; index++ )
        {
            var line = lines[index];
            var spaces = LeadingSpaces( line );
            if ( HasBox( line ) )
            {
                lines[index] = line[..spaces] + (untick ? Unchecked : Checked) + line[(spaces + Unchecked.Length)..];
            }
            else if ( boxes.Length == 0 && !string.IsNullOrWhiteSpace( line ) )
            {
                lines[index] = line[..spaces] + Unchecked + line[spaces..];
            }
        }

        return string.Join( '\n', lines );
    }
}
