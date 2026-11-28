using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Domain;
using SkiaSharp.HarfBuzz;

namespace SharpMarker.Rendering;

/// <summary>Both sides of a directional boundary, plus grapheme coverage for disjoint highlights.</summary>
internal sealed class DirectionalCarets
{
    private sealed class AlternateKeyComparer : IEqualityComparer<(int Offset, float X)>
    {
        internal long Comparisons { get; private set; }

        public bool Equals( (int Offset, float X) left, (int Offset, float X) right )
        {
            Comparisons++;

            return left.Offset == right.Offset && left.X.Equals( right.X );
        }

        public int GetHashCode( (int Offset, float X) key ) => HashCode.Combine( key.Offset, key.X );
    }

    private readonly List<(CaretStop Stop, sbyte Level, bool Trailing)> _stops = [];

    private readonly List<TextSpan> _spans = [];

    private readonly string _text;

    private readonly int _offset;

    private readonly sbyte _baseLevel;

    private readonly int[] _boundaries;

    private readonly int _visibleLength;

    private readonly AlternateKeyComparer _alternateKeyComparer;

    private readonly HashSet<(int Offset, float X)> _alternateKeys;

    private int _boundaryCursor;

    internal DirectionalCarets( string text, int offset, sbyte baseLevel, bool softWrap )
    {
        _text = text;
        _offset = offset;
        _baseLevel = baseLevel;
        _boundaries = StringInfo.ParseCombiningCharacters( text ).Append( text.Length ).ToArray( );
        _visibleLength = softWrap ? text.TrimEnd( ).Length : text.Length;
        _alternateKeyComparer = new( );
        _alternateKeys = new( _alternateKeyComparer );
    }

    internal long AlternativeKeyComparisons => _alternateKeyComparer.Comparisons;

    internal void Add( int start, int end, sbyte level, SKShaper.Result shaped, float[] glyphAdvances, float origin )
    {
        var widths = new SortedDictionary<int, float>( );
        for ( var index = 0; index < shaped.Clusters.Length; index++ )
        {
            var cluster = start + ( int ) shaped.Clusters[index];
            widths[cluster] = widths.GetValueOrDefault( cluster ) + glyphAdvances[index];
        }

        var rtl = (level & 1) != 0;
        var x = origin + (rtl ? shaped.Width : 0);
        var clusters = widths.Keys.Append( end ).ToArray( );
        for ( var index = 0; index + 1 < clusters.Length; index++ )
        {
            var cluster = clusters[index];
            var last = clusters[index + 1];
            var stops = ClusterStops( _boundaries, ref _boundaryCursor, cluster, last );
            var advance = widths[cluster] / Math.Max( 1, stops.Length - 1 );
            for ( var stop = 0; stop + 1 < stops.Length; stop++ )
            {
                var next = x + (rtl ? -advance : advance);
                _stops.Add( (new( _offset + stops[stop], x ), level, false) );
                _stops.Add( (new( _offset + stops[stop + 1], next ), level, true) );
                _spans.Add( new( _offset + stops[stop], _offset + stops[stop + 1], MathF.Min( x, next ), MathF.Max( x, next ), rtl ) );
                x = next;
            }
        }
    }

    internal static int[] ClusterStops( IReadOnlyList<int> boundaries, ref int cursor, int first, int last )
    {
        var stops = new List<int>( );
        while ( cursor < boundaries.Count && boundaries[cursor] < first )
        {
            cursor++;
        }

        while ( cursor < boundaries.Count && boundaries[cursor] < last )
        {
            stops.Add( boundaries[cursor] );
            cursor++;
        }

        stops.Add( last );

        return stops.ToArray( );
    }

    private IEnumerable<IGrouping<int, (CaretStop Stop, sbyte Level, bool Trailing)>> LogicalCaretGroups( ) => _stops
        .GroupBy( entry => entry.Stop.Offset )
        .OrderBy( group => group.Key );

    private static (CaretStop Stop, sbyte Level, bool Trailing)[] OrderCandidates( IEnumerable<(CaretStop Stop, sbyte Level, bool Trailing)> candidates ) =>
        candidates
            .OrderBy( entry => entry.Level )
            .ThenBy( entry => entry.Trailing )
            .ToArray( );

    private bool TryAddAlternative( CaretStop candidate, CaretStop primary )
    {
        var different = MathF.Abs( candidate.X - primary.X ) > TextLineGeometry.PositionTolerance;
        if ( !different )
        {
            return false;
        }

        return _alternateKeys.Add( (candidate.Offset, candidate.X) );
    }

    private CaretStop StrongCaretAtLineEdge( CaretStop stop, float minimum, float maximum )
    {
        var rtl = (_baseLevel & 1) != 0;
        if ( stop.Offset == _offset )
        {
            return stop with { X = rtl ? maximum : minimum };
        }

        if ( stop.Offset == _offset + _text.Length )
        {
            return stop with { X = rtl ? minimum : maximum };
        }

        return stop;
    }

    internal TextLine Build( float baseline, float top, float height )
    {
        var minimum = _spans.Count == 0 ? 0 : _spans.Min( span => span.Left );
        var maximum = _spans.Count == 0 ? 0 : _spans.Max( span => span.Right );
        var primary = ImmutableArray.CreateBuilder<CaretStop>( );
        var alternate = ImmutableArray.CreateBuilder<CaretStop>( );
        if ( _stops.Count == 0 )
        {
            _stops.Add( (new( _offset, minimum ), _baseLevel, false) );
        }

        var collapsedX = (_baseLevel & 1) != 0 ? minimum : maximum;
        foreach ( var boundary in _boundaries )
        {
            if ( boundary > _visibleLength )
            {
                _stops.Add( (new( _offset + boundary, collapsedX ), _baseLevel, true) );
            }
        }

        foreach ( var group in LogicalCaretGroups( ) )
        {
            // Prefer the paragraph's strong caret. The other run edge remains reachable by pointer and arrows.
            var candidates = OrderCandidates( group );
            var chosen = StrongCaretAtLineEdge( candidates[0].Stop, minimum, maximum );
            primary.Add( chosen );
            foreach ( var candidate in candidates.Select( entry => entry.Stop ) )
            {
                if ( TryAddAlternative( candidate, chosen ) )
                {
                    alternate.Add( candidate );
                }
            }
        }

        if ( primary.Count == 0 )
        {
            primary.Add( new( _offset, 0 ) );
        }

        return new( _text, _offset, baseline, primary.ToImmutable( ), top, height )
        {
            RightToLeft = (_baseLevel & 1) != 0,
            AlternateCarets = alternate.ToImmutable( ),
            Spans = [.. _spans.OrderBy( span => span.Left )]
        };
    }
}
