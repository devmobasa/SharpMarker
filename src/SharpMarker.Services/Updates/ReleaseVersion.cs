using System.Globalization;

namespace SharpMarker.Services.Updates;

/// <summary>Strict semantic versions, with build metadata excluded from release identity and ordering.</summary>
internal sealed record ReleaseVersion( ulong Major, ulong Minor, ulong Patch, string? PreRelease ) : IComparable<ReleaseVersion>
{
    private const int CoreParts = 3;

    private const int MaximumVersionCharacters = 128;

    public string Identity => FormattableString.Invariant( $"{Major}.{Minor}.{Patch}" ) + (PreRelease is null ? "" : "-" + PreRelease);

    public static ReleaseVersion? Parse( string text )
    {
        var value = text.Trim( );
        if ( value.Length > MaximumVersionCharacters )
        {
            return null;
        }

        if ( value.StartsWith( 'v' ) )
        {
            value = value[1..];
        }

        var metadata = value.Split( '+' );
        if ( metadata.Length > 2 || (metadata.Length == 2 && !AreIdentifiers( metadata[1], false )) )
        {
            return null;
        }

        var parts = metadata[0].Split( '-', 2 );
        var core = parts[0].Split( '.' );
        if ( core.Length != CoreParts || !TryNumber( core[0], out var major ) ||
             !TryNumber( core[1], out var minor ) || !TryNumber( core[2], out var patch ) )
        {
            return null;
        }

        var pre = parts.Length == 2 ? parts[1] : null;
        if ( pre is not null && !AreIdentifiers( pre, true ) )
        {
            return null;
        }

        return new( major, minor, patch, pre );
    }

    public int CompareTo( ReleaseVersion? other )
    {
        if ( other is null )
        {
            return 1;
        }

        var core = (Major, Minor, Patch).CompareTo( (other.Major, other.Minor, other.Patch) );
        if ( core != 0 )
        {
            return core;
        }

        if ( PreRelease is null || other.PreRelease is null )
        {
            if ( PreRelease is not null )
            {
                return -1;
            }

            return other.PreRelease is null ? 0 : 1;
        }

        return CompareIdentifiers( PreRelease.Split( '.' ), other.PreRelease.Split( '.' ) );
    }

    private static int CompareIdentifiers( string[] left, string[] right )
    {
        for ( var index = 0; index < Math.Min( left.Length, right.Length ); index++ )
        {
            var order = CompareIdentifier( left[index], right[index] );
            if ( order != 0 )
            {
                return order;
            }
        }

        return left.Length.CompareTo( right.Length );
    }

    private static int CompareIdentifier( string left, string right )
    {
        var leftNumeric = left.All( char.IsAsciiDigit );
        var rightNumeric = right.All( char.IsAsciiDigit );
        if ( leftNumeric != rightNumeric )
        {
            return leftNumeric ? -1 : 1;
        }

        if ( leftNumeric && left.Length != right.Length )
        {
            return left.Length.CompareTo( right.Length );
        }

        return string.CompareOrdinal( left, right );
    }

    private static bool TryNumber( string text, out ulong number ) =>
        ulong.TryParse( text, NumberStyles.None, CultureInfo.InvariantCulture, out number ) && (text.Length == 1 || text[0] != '0');

    private static bool AreIdentifiers( string text, bool preRelease ) => text.Split( '.' ).All( part => IsIdentifier( part, preRelease ) );

    private static bool IsIdentifier( string part, bool preRelease ) => part.Length > 0 &&
        part.All( character => char.IsAsciiLetterOrDigit( character ) || character == '-' ) &&
        (!preRelease || part.Length == 1 || part[0] != '0' || !part.All( char.IsAsciiDigit ));
}
