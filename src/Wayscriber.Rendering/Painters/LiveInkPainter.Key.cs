using Wayscriber.Domain;
using Wayscriber.Interaction.Boards;

namespace Wayscriber.Rendering.Painters;

/// <summary>
/// The key of the ink being drawn, which this painter alone holds: the stroke, its width and placement, how many points it has and where
/// it ends, and the ink colour and ground its halo is looked for over. Each part built for the ink keeps only how far it has got, and is
/// reset here when its share of the key changes, when a frame ends without ink, when the painter is disposed, and when the halo or the
/// pixels beneath change.
/// </summary>
internal sealed partial class LiveInkPainter
{
    private readonly record struct LiveInkKey( ShapeId Id, float Width, Placement Placement, int Count, Point2 End, Rgba Ink, HaloGround Ground );

    /// <summary>The parts built for the ink being drawn, and the share of its key each is built for.</summary>
    [Flags]
    private enum Parts
    {
        None = 0,

        /// <summary>The path so far and the index of its blocks: the stroke, its points and where it ends.</summary>
        Path = 1,

        /// <summary>The halo sampled along the ink: the stroke, its points and where it ends, its ink colour and the ground.</summary>
        Halo = 2,

        /// <summary>Pressure ink's outline and halo outline, which keep its last point outside them: the stroke, its width and its points.</summary>
        Outlines = 4,

        /// <summary>
        /// The stretches of pressure ink found faint, which the sampler keeps: the stroke, its width, placement and points, its ink colour and
        /// the ground.
        /// </summary>
        Stretches = 8,

        All = Path | Halo | Outlines | Stretches
    }

    /// <summary>The key the parts were last built for; none before the first paint and after every part was reset.</summary>
    private LiveInkKey? _key;

    /// <summary>Resets the parts whose share of the key this ink changes, and takes its key; another stroke or fewer points reset them all.</summary>
    private void Track( InkVisual ink )
    {
        var shape = ink.Prototype;
        var end = ink.Count > 0 ? ink.PointAt( ink.Count - 1 ) : default;
        var key = new LiveInkKey( shape.Id, shape.Style.Width, shape.Placement, ink.Count, end, painter.Ink( shape.Style.Stroke ), sampler.LiveGround( ) );
        Reset( Stale( _key, key, ink ) );
        _key = key;
    }

    private static Parts Stale( LiveInkKey? held, LiveInkKey key, InkVisual ink )
    {
        if ( held is not { } before || before.Id != key.Id || key.Count < before.Count )
        {
            return Parts.All;
        }

        // The ink no longer passes where it ended, as the freeform polygon's draft ends at the pointer: the parts that hold that point go.
        var stale = Parts.None;
        if ( before.Count > 0 && ink.PointAt( before.Count - 1 ) != before.End )
        {
            stale |= Parts.Path | Parts.Halo;
        }

        if ( before.Width != key.Width )
        {
            stale |= Parts.Outlines | Parts.Stretches;
        }

        if ( before.Placement != key.Placement )
        {
            stale |= Parts.Stretches;
        }

        if ( before.Ink != key.Ink || before.Ground != key.Ground )
        {
            stale |= Parts.Halo | Parts.Stretches;
        }

        return stale;
    }

    /// <summary>Lets go of the halos found under the ink, as when the halo is turned on or off or the pixels beneath change.</summary>
    internal void ForgetHalos( ) => Reset( Parts.Halo | Parts.Stretches );

    /// <summary>Lets go of the ink last drawn, its paths and its halo, as a frame ends with no ink showing.</summary>
    internal void Forget( )
    {
        Reset( Parts.All );
        _key = null;
    }

    private void Reset( Parts parts )
    {
        if ( parts.HasFlag( Parts.Path ) )
        {
            _inkPrefix?.Dispose( );
            _inkPrefix = null;
            _inkBuilder?.Dispose( );
            _inkBuilder = null;
            _inkCount = 0;
            _inkBounds = null;
            _inkRegions.Clear( );
        }

        if ( parts.HasFlag( Parts.Halo ) )
        {
            ResetInkHalo( );
        }

        if ( parts.HasFlag( Parts.Outlines ) )
        {
            _pressureInk?.Dispose( );
            _pressureInk = null;
            _pressureHalo?.Dispose( );
            _pressureHalo = null;
        }

        if ( parts.HasFlag( Parts.Stretches ) )
        {
            sampler.ForgetLiveStretches( );
        }
    }
}
