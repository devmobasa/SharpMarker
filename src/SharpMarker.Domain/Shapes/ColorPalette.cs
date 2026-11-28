using System.Collections.Immutable;

namespace SharpMarker.Domain;

public sealed record ColorPalette( string Name, ImmutableArray<Rgba> Colors, ImmutableArray<string>? Labels = null )
{
    /// <summary>One representation for every producer: trimmed labels, no empty tail, and null when no colour is named.</summary>
    public ImmutableArray<string>? Labels
    {
        get;
        init => field = NormalizeLabels( value );
    } = NormalizeLabels( Labels );

    private static ImmutableArray<string>? NormalizeLabels( ImmutableArray<string>? value )
    {
        if ( value is not { IsDefaultOrEmpty: false } labels )
        {
            return null;
        }

        var count = labels.Length;
        while ( count > 0 && string.IsNullOrWhiteSpace( labels[count - 1] ) )
        {
            count--;
        }

        if ( count == 0 )
        {
            return null;
        }

        var normalized = ImmutableArray.CreateBuilder<string>( count );
        for ( var index = 0; index < count; index++ )
        {
            normalized.Add( labels[index]?.Trim( ) ?? "" );
        }

        return normalized.MoveToImmutable( );
    }
}
