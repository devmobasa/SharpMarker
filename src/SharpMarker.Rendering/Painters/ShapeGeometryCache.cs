using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// The geometry a shape painter keeps between paints: each shape's path, and a pressure stroke's grown halo, within the path budget; each
/// shape's painted and local bounds; and the targets resolved for the last two previews, with their bounds once asked for. It decides
/// nothing about failures or previews: the painter works the bounds and the resolutions out and keeps them here.
/// </summary>
internal sealed partial class ShapeGeometryCache( long pathBudget ) : IDisposable
{
    private sealed record PathEntry( Shape Geometry, SKPath Path ) : IDisposable
    {
        internal SKPath? Halo { get; init; }

        public void Dispose( )
        {
            Path.Dispose( );
            Halo?.Dispose( );
        }
    }

    /// <summary>
    /// The targets resolved for one preview, with their painted bounds once asked for. Damage, painting and text references ask for the same
    /// target several times a frame; each is resolved once. Two are kept, since a frame's damage looks at the preview before it too.
    /// </summary>
    internal sealed class ResolvedPreview
    {
        internal ShapePreviewVisual? Preview { get; set; }

        internal Dictionary<ShapeId, (Shape Source, Shape? Shape, Rect2? Bounds)> Targets { get; } = [];
    }

    private readonly NativeCache<ShapeId, PathEntry> _paths = new( pathBudget, keepsFrame: true );

    private readonly Dictionary<ShapeId, (Shape Source, Rect2 Bounds, Rect2 Local)> _bounds = [];

    private readonly List<ShapeId> _retiredBounds = [];

    private ResolvedPreview _resolved = new( );

    private ResolvedPreview _resolvedBefore = new( );

    internal CacheUsage PathUsage => _paths.Usage;

    internal SKPath Path( Shape shape, bool rimmed )
    {
        if ( _paths.TryGet( shape.Id, out var cached ) && SameGeometry( cached.Geometry, shape ) && HasRequiredHalo( shape, cached, rimmed ) )
        {
            return cached.Path;
        }

        if ( shape is ArrowShape arrow )
        {
            var outline = ArrowOutline( arrow );
            _paths.Put( shape.Id, new( shape, outline ), 256 );

            return outline;
        }

        if ( shape is StrokeShape { Pressure: not null } pressure )
        {
            var outline = PressureInk.Build( PressureInk.Visual( pressure ) );
            var halo = rimmed && ShapePainter.Haloed( shape ) ? HaloOutline( pressure ) : null;
            var charge = PressureInk.Charge( outline ) + (halo is null ? 0 : PressureInk.Charge( halo ));
            _paths.Put( shape.Id, new( shape, outline ) { Halo = halo }, charge );

            return outline;
        }

        using var builder = new SKPathBuilder( );
        switch ( shape )
        {
            case RectangleShape rectangle:
                builder.AddRoundRect( SKRect.Create( rectangle.Size.Width, rectangle.Size.Height ), rectangle.CornerRadius, rectangle.CornerRadius );

                break;
            case EllipseShape ellipse:
                builder.AddOval( SKRect.Create( ellipse.Size.Width, ellipse.Size.Height ) );

                break;
            case CalloutShape callout:
                builder.AddCircle( 0, 0, callout.Radius );

                break;
            case StampShape stamp:
                StampGlyphPaths.Add( builder, stamp.Glyph, stamp.Size );

                break;
            case StrokeShape stroke:
                Polyline( builder, stroke.Points );

                break;
            case PolygonShape polygon:
                Polyline( builder, polygon.Vertices );
                builder.Close( );

                break;
            case LineShape line:
                builder.MoveTo( RenderPrimitives.Point( line.Start ) );
                builder.LineTo( RenderPrimitives.Point( line.End ) );

                break;
            default:
                throw new ArgumentException( "Unsupported path kind." );
        }

        var path = builder.Detach( );
        var bytes = shape is StrokeShape ink ? ink.Points.Length * 16L + 128 : shape is PolygonShape poly ? poly.Vertices.Length * 16L + 128 : 256;
        _paths.Put( shape.Id, new( shape, path ), bytes );

        return path;
    }

    /// <summary>A pressure stroke's outline grown by its halo's reach, as the halo under it is drawn.</summary>
    private static SKPath HaloOutline( StrokeShape pressure ) => PressureInk.Build( PressureInk.Visual( pressure ), ShapePainter.HaloReach( pressure.Style ) );

    /// <summary>The grown outline a pressure stroke's halo is drawn from, built with its path when the halo shows.</summary>
    internal SKPath PressureHalo( StrokeShape shape, bool rimmed )
    {
        Path( shape, rimmed );
        _paths.TryGet( shape.Id, out var entry );

        return entry.Halo!;
    }

    private static bool HasRequiredHalo( Shape shape, PathEntry cached, bool rimmed ) =>
        !rimmed || shape is not StrokeShape { Pressure: not null, Kind: StrokeKind.Pen } || cached.Halo is not null;

    private static bool SameGeometry( Shape left, Shape right ) => (left, right) switch
    {
        (StrokeShape a, StrokeShape b ) => a.Points == b.Points && a.Pressure == b.Pressure &&
                                         (a.Pressure is null || a.Style.Width == b.Style.Width),
        (RectangleShape a, RectangleShape b ) => a.Size == b.Size && a.CornerRadius == b.CornerRadius,
        (EllipseShape a, EllipseShape b ) => a.Size == b.Size,
        (CalloutShape a, CalloutShape b ) => a.Radius == b.Radius,
        (StampShape a, StampShape b ) => a.Glyph == b.Glyph && a.Size == b.Size,
        (PolygonShape a, PolygonShape b ) => a.Vertices == b.Vertices,
        (LineShape a, LineShape b ) => a.Start == b.Start && a.End == b.End,
        (ArrowShape a, ArrowShape b ) => a.Start == b.Start &&
                                        a.End == b.End &&
                                        a.ArrowStyle == b.ArrowStyle &&
                                        a.Heads == b.Heads &&
                                        a.Bend == b.Bend &&
                                        a.HeadAngle == b.HeadAngle &&
                                        a.HeadLength == b.HeadLength &&
                                        a.Style.Width == b.Style.Width &&
                                        a.Style.Cap == b.Style.Cap &&
                                        a.Style.Join == b.Style.Join,
        _ => false
    };

    private static void Polyline( SKPathBuilder builder, ImmutableArray<Point2> points )
    {
        if ( points.IsEmpty )
        {
            return;
        }

        builder.MoveTo( RenderPrimitives.Point( points[0] ) );
        for ( var index = 1; index < points.Length; index++ )
        {
            builder.LineTo( RenderPrimitives.Point( points[index] ) );
        }
    }

    /// <summary>The painted and local bounds kept for this shape, when they were worked out for it as it is.</summary>
    internal bool TryGetBounds( Shape shape, out Rect2 painted, out Rect2 local )
    {
        if ( _bounds.TryGetValue( shape.Id, out var cached ) && ReferenceEquals( cached.Source, shape ) )
        {
            painted = cached.Bounds;
            local = cached.Local;

            return true;
        }

        painted = default;
        local = default;

        return false;
    }

    internal void KeepBounds( Shape shape, Rect2 painted, Rect2 local ) => _bounds[shape.Id] = (shape, painted, local);

    /// <summary>Lets go of every shape's bounds, as when a change of halo changes how far shapes paint.</summary>
    internal void ForgetBounds( ) => _bounds.Clear( );

    /// <summary>The resolutions kept for this preview, started afresh in place of the older of the two kept when it is a new one.</summary>
    internal ResolvedPreview Resolved( ShapePreviewVisual preview )
    {
        if ( ReferenceEquals( _resolved.Preview, preview ) )
        {
            return _resolved;
        }

        if ( !ReferenceEquals( _resolvedBefore.Preview, preview ) )
        {
            _resolvedBefore.Targets.Clear( );
            _resolvedBefore.Preview = preview;
        }

        (_resolved, _resolvedBefore) = (_resolvedBefore, _resolved);

        return _resolved;
    }

    /// <summary>
    /// Lets go of the kept resolutions: once the scene they were resolved from or the halo their bounds took in changes, and once no preview
    /// shows.
    /// </summary>
    internal void ForgetResolvedPreviews( )
    {
        _resolved.Targets.Clear( );
        _resolved.Preview = null;
        _resolvedBefore.Targets.Clear( );
        _resolvedBefore.Preview = null;
    }

    /// <summary>Keeps the paths and bounds of the shapes still shown, and lets go of the rest.</summary>
    internal void Retain( HashSet<ShapeId> ids )
    {
        _retiredBounds.Clear( );
        foreach ( var id in _bounds.Keys )
        {
            if ( !ids.Contains( id ) )
            {
                _retiredBounds.Add( id );
            }
        }

        foreach ( var id in _retiredBounds )
        {
            _bounds.Remove( id );
        }

        _retiredBounds.Clear( );
        _paths.Retain( ids );
    }

    internal void Trim( ) => _paths.Trim( );

    public void Dispose( )
    {
        _paths.Dispose( );
        _bounds.Clear( );
    }
}
