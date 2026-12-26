using System.Globalization;

namespace SharpMarker.Tooling;

/// <summary>One 1-based slice of a sharded readability validation run, written <c>INDEX/TOTAL</c>.</summary>
public readonly record struct ReadabilityShard( int Index, int Total )
{
    public static ReadabilityShard Parse( string text )
    {
        if ( string.IsNullOrWhiteSpace( text ) )
        {
            throw new ArgumentException( "Shard must be in the form INDEX/TOTAL with 1 <= INDEX <= TOTAL.", nameof( text ) );
        }

        var parts = text.Split( '/' );
        if ( parts.Length != 2 )
        {
            throw InvalidShard( text );
        }

        var validIndex = int.TryParse( parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var index );
        var validTotal = int.TryParse( parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var total );
        if ( !validIndex || !validTotal || total < 1 || index < 1 || index > total )
        {
            throw InvalidShard( text );
        }

        return new ReadabilityShard( index, total );
    }

    public override string ToString( ) => $"{Index}/{Total}";

    private static ArgumentException InvalidShard( string text )
    {
        return new ArgumentException( $"Invalid shard '{text}'. Expected INDEX/TOTAL with 1 <= INDEX <= TOTAL.", nameof( text ) );
    }
}
