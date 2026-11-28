using System.Collections.Immutable;

namespace SharpMarker.Domain;

/// <summary>The stable top-to-bottom, then left-to-right order shared by Find text and text exports.</summary>
public static class PageReadingOrder
{
    public static ImmutableArray<T> Order<T>( IEnumerable<T> entries, Func<T, Rect2> bounds ) => entries
        .OrderBy( entry => bounds( entry ).Top )
        .ThenBy( entry => bounds( entry ).Left )
        .ToImmutableArray( );
}
