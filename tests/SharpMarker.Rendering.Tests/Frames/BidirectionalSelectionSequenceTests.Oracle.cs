using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

public sealed partial class BidirectionalSelectionSequenceTests
{
    private static VisualCluster[] VisualClusters( TextLine line ) => line.Spans
        .Select( span => new VisualCluster( span.Start, span.End, span.Left, span.Right, span.RightToLeft ) )
        .OrderBy( cluster => cluster.Left )
        .ToArray( );

    private static int VisualRightToLeftRunCount( VisualCluster[] clusters )
    {
        var count = 0;
        var inRightToLeftRun = false;
        foreach ( var cluster in clusters )
        {
            if ( cluster.RightToLeft && !inRightToLeftRun )
            {
                count++;
            }

            inRightToLeftRun = cluster.RightToLeft;
        }

        return count;
    }

    private static VisualStop[] VisualStops( TextLine line, VisualCluster[] clusters ) => clusters
        .SelectMany( ClusterStops )
        .DistinctBy( stop => (stop.Offset, stop.X) )
        .OrderBy( stop => stop.X )
        .ThenByDescending( stop => IsPrimaryStop( line, stop ) )
        .ThenBy( stop => stop.Offset )
        .ToArray( );

    private static bool IsPrimaryStop( TextLine line, VisualStop stop ) => line.Carets.Any( candidate =>
        candidate.Offset == stop.Offset && MathF.Abs( candidate.X - stop.X ) < TextLineGeometry.PositionTolerance );

    private static IEnumerable<VisualStop> ClusterStops( VisualCluster cluster )
    {
        int left;
        int right;
        if ( cluster.RightToLeft )
        {
            left = cluster.End;
            right = cluster.Start;
        }
        else
        {
            left = cluster.Start;
            right = cluster.End;
        }

        yield return new( left, cluster.Left );
        yield return new( right, cluster.Right );
    }

    private static VisualStop VisualTarget( string value, TextLine line, VisualCluster[] clusters, VisualStop current,
        int direction, bool word )
    {
        var adjacent = AdjacentClusterStop( line, clusters, current, direction );
        if ( !word )
        {
            return adjacent;
        }

        // Read the visible cells in arrow order: skip spaces, then cross one word/category.
        // Each cell supplies its own exit boundary; no primary-caret lookup can change its side.
        var remaining = clusters
            .Where( cluster => IsInDirection( ExitStop( cluster, direction ), current, direction ) )
            .OrderBy( cluster => direction < 0 ? -cluster.Left : cluster.Left );
        var target = current;
        var wordCells = new List<VisualCluster>( );
        int? category = null;
        foreach ( var cluster in remaining )
        {
            var nextCategory = WordCategory( value[cluster.Start] );
            if ( category is { } wordCategory && nextCategory != wordCategory )
            {
                break;
            }

            target = ExitStop( cluster, direction );
            if ( nextCategory != WhitespaceWordCategory )
            {
                category = nextCategory;
                wordCells.Add( cluster );
            }
        }

        if ( wordCells.Count == 0 )
        {
            return target;
        }

        // The active side determines which logical end of the visible word the arrow reaches.
        var logicalDirection = Math.Sign( adjacent.Offset - current.Offset );
        if ( logicalDirection == 0 )
        {
            logicalDirection = line.RightToLeft ? -direction : direction;
        }

        var offset = logicalDirection < 0 ? wordCells.Min( cell => cell.Start ) : wordCells.Max( cell => cell.End );
        var boundaries = clusters
            .SelectMany( ClusterStops )
            .Where( stop => stop.Offset == offset )
            .ToArray( );

        return direction < 0 ? boundaries.MinBy( stop => stop.X ) : boundaries.MaxBy( stop => stop.X );
    }

    private static VisualStop AdjacentClusterStop( TextLine line, VisualCluster[] clusters, VisualStop current, int direction )
    {
        foreach ( var cluster in clusters )
        {
            if ( !IsEntryStop( cluster, current, direction ) )
            {
                continue;
            }

            return ExitStop( cluster, direction );
        }

        var candidates = VisualStops( line, clusters )
            .Where( stop => IsInDirection( stop, current, direction ) )
            .OrderBy( stop => stop.X )
            .DistinctBy( stop => stop.X )
            .ToArray( );
        if ( candidates.Length == 0 )
        {
            return current;
        }

        if ( direction < 0 )
        {
            return candidates[^1];
        }

        return candidates[0];
    }

    private static bool IsEntryStop( VisualCluster cluster, VisualStop current, int direction )
    {
        var entry = EntryStop( cluster, direction );

        return entry.Offset == current.Offset && MathF.Abs( entry.X - current.X ) < TextLineGeometry.PositionTolerance;
    }

    private static bool IsInDirection( VisualStop stop, VisualStop current, int direction )
    {
        if ( direction < 0 )
        {
            return stop.X < current.X - TextLineGeometry.PositionTolerance;
        }

        return stop.X > current.X + TextLineGeometry.PositionTolerance;
    }

    private static VisualStop ExitStop( VisualCluster cluster, int direction )
    {
        int offset;
        float x;
        if ( direction < 0 )
        {
            if ( cluster.RightToLeft )
            {
                offset = cluster.End;
            }
            else
            {
                offset = cluster.Start;
            }

            x = cluster.Left;
        }
        else
        {
            if ( cluster.RightToLeft )
            {
                offset = cluster.Start;
            }
            else
            {
                offset = cluster.End;
            }

            x = cluster.Right;
        }

        return new( offset, x );
    }

    private static int WordCategory( char character )
    {
        if ( char.IsWhiteSpace( character ) )
        {
            return WhitespaceWordCategory;
        }

        if ( char.IsLetterOrDigit( character ) )
        {
            return TextWordCategory;
        }

        return PunctuationWordCategory;
    }

    private static VisualStop ResolveAnchor( VisualCluster[] clusters, VisualStop current, int direction )
    {
        foreach ( var cluster in clusters )
        {
            float edgeX;
            if ( direction < 0 )
            {
                edgeX = cluster.Right;
            }
            else
            {
                edgeX = cluster.Left;
            }

            if ( MathF.Abs( edgeX - current.X ) >= TextLineGeometry.PositionTolerance )
            {
                continue;
            }

            var entry = EntryStop( cluster, direction );
            if ( entry.Offset != current.Offset )
            {
                return entry;
            }
        }

        return current;
    }

    private static int SpanEntryOffset( VisualCluster cluster, int direction )
    {
        if ( direction < 0 )
        {
            if ( cluster.RightToLeft )
            {
                return cluster.Start;
            }

            return cluster.End;
        }

        if ( cluster.RightToLeft )
        {
            return cluster.End;
        }

        return cluster.Start;
    }

    private static VisualStop EntryStop( VisualCluster cluster, int direction )
    {
        var offset = SpanEntryOffset( cluster, direction );
        if ( direction < 0 )
        {
            return new( offset, cluster.Right );
        }

        return new( offset, cluster.Left );
    }

    private static string VisualSelectionText( string value, VisualCluster[] clusters, VisualStop anchor, VisualStop caret )
    {
        var left = MathF.Min( anchor.X, caret.X );
        var right = MathF.Max( anchor.X, caret.X );
        if ( right - left < TextLineGeometry.PositionTolerance )
        {
            return "";
        }

        var selectedClusters = clusters
            .Where( cluster => cluster.Left >= left - TextLineGeometry.PositionTolerance &&
                               cluster.Right <= right + TextLineGeometry.PositionTolerance )
            .OrderBy( cluster => cluster.Start )
            .Select( cluster => value[cluster.Start..cluster.End] );

        return string.Concat( selectedClusters );
    }

    private static string SelectedText( string value, int anchor, int caret ) =>
        value[Math.Min( anchor, caret )..Math.Max( anchor, caret )];

    private static string RenderedSelectionText( InteractionController app, string value, VisualCluster[] clusters )
    {
        var selection = app.Build( )
            .Select( node => node.Payload )
            .OfType<TextSelectionVisual>( )
            .SingleOrDefault( );
        if ( selection is null )
        {
            return "";
        }

        var selectedClusters = clusters
            .Where( cluster => selection.Rectangles.Any( rectangle =>
                rectangle.Left <= cluster.Left + TextLineGeometry.PositionTolerance &&
                rectangle.Right >= cluster.Right - TextLineGeometry.PositionTolerance ) )
            .OrderBy( cluster => cluster.Start )
            .Select( cluster => value[cluster.Start..cluster.End] );

        return string.Concat( selectedClusters );
    }

    private sealed record VisualCluster( int Start, int End, float Left, float Right, bool RightToLeft );

    private readonly record struct VisualStop( int Offset, float X );

    private readonly record struct SelectionKey( KeyCode Key, bool Word );
}
