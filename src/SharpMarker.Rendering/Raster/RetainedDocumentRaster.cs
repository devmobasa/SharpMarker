using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering;

/// <summary>
/// Owns the retained document raster: its pixels, the view and device scale they show, the backdrop beneath them and the spare
/// surface that pans and view rebases swap with. The frame composer paints into it and composites from it.
/// </summary>
/// <remarks>
/// Its steps come in one order, which its phase holds and every step checks. A paint runs from <see cref="BeginPaint"/> to
/// <see cref="EndPaint"/>; a shift by whole pixels owes the strips it exposes until <see cref="EndPaint"/> seals it again; a rebase paints the
/// spare from <see cref="BeginRebase"/> until <see cref="Promote"/>, and the sealed pixels stay readable meanwhile. A step out of order throws
/// in every build before it touches a pixel, so the raster stays as it was; a frame that throws <see cref="Abandon"/>s it, and the next frame
/// paints it in full.
/// </remarks>
internal sealed class RetainedDocumentRaster : IDisposable
{
    private enum Phase
    {
        /// <summary>No surface yet.</summary>
        Unallocated,

        /// <summary>A surface of the current format with nothing sealed in it.</summary>
        Empty,

        /// <summary>The snapshot is released and the surface is being painted.</summary>
        Painting,

        /// <summary>The surface is sealed into the snapshot that composition reads.</summary>
        Sealed,

        /// <summary>The pixels moved into the spare surface by whole pixels; the strips they exposed are owed before it is sealed again.</summary>
        Shifted,

        /// <summary>Still sealed, while the spare surface is painted with a rebased view that will replace it.</summary>
        Rebasing
    }

    private readonly SKPaint _copy = new( ) { BlendMode = SKBlendMode.Src };

    private SKSurface? _surface;

    private SKSurface? _spare;

    private Phase _phase;

    /// <summary>
    /// The sealed snapshot that composition reads, also while a rebase is painted. Null while nothing is sealed, a paint is under way or
    /// shifted strips are owed.
    /// </summary>
    internal SKImage? Image { get; private set; }

    /// <summary>The live surface. Painters receive it as the raster beneath dependent filters.</summary>
    internal SKSurface? Surface => _surface;

    /// <summary>The background image raster at the raster's view, painted beneath the document. Null when the background is painted directly.</summary>
    internal SKImage? Backdrop { get; private set; }

    internal SKImageInfo Info { get; private set; }

    /// <summary>Where the kept pixels lie on the output once scaled by <paramref name="ratio"/> and moved.</summary>
    internal Rect2 Placed( float left, float top, float ratio ) => new( left, top, left + Info.Width * ratio, top + Info.Height * ratio );

    /// <summary>The view the pixels show. A transformed raster may show a snapped or rebased view rather than the presented one.</summary>
    internal Viewport? View { get; private set; }

    internal float Scale { get; private set; }

    /// <summary>
    /// Where the board's origin lies in the pixels, in device pixels: placed afresh by a sharp paint of the whole raster, and moved with the
    /// pixels by whole pixels, so paper painted into part of them later joins what is there exactly.
    /// </summary>
    internal (double X, double Y) BoardOrigin { get; set; }

    /// <summary>The pixels were shifted or rebased during view motion, so they are not a sharp paint of <see cref="View"/>.</summary>
    internal bool Transformed { get; private set; }

    /// <summary>Surfaces allocated over the raster's lifetime: the raster and its spare.</summary>
    internal int Allocations { get; private set; }

    /// <summary>True only when the raster represents this exact view rather than a transformed preview.</summary>
    internal bool IsSharp( Viewport viewport ) => Image is not null && !Transformed && View == viewport;

    /// <summary>The kept pixels when they are a sharp paint of this view at this device scale; the raster keeps owning them.</summary>
    internal SKImage? SharpImage( Viewport viewport, float scale ) => Scale == scale && IsSharp( viewport ) ? Image : null;

    /// <summary>
    /// Whether a frame at this view must repaint the raster in full rather than diff its document: nothing is sealed, or it was sealed in
    /// another format, view or scale.
    /// </summary>
    internal bool Invalidates( SKImageInfo info, Viewport viewport, float scale ) =>
        _phase is not Phase.Sealed || Info != info || View != viewport || Scale != scale;

    /// <summary>Whether the sealed pixels can be shifted or scaled to preview this view of the same document.</summary>
    internal bool CanTransform( SKImageInfo info, Viewport viewport, float scale ) =>
        Image is not null && Info == info && Scale == scale && View is { } before && before.Size == viewport.Size && before.Frozen == viewport.Frozen;

    /// <summary>Allocates the raster for this pixel format and size. A change drops the snapshot and the spare surface.</summary>
    internal void Ensure( SKImageInfo info )
    {
        Require( _phase is not (Phase.Painting or Phase.Rebasing), nameof( Ensure ) );
        if ( _surface is not null && Info == info )
        {
            return;
        }

        Image?.Dispose( );
        Image = null;
        _surface?.Dispose( );
        _spare?.Dispose( );
        _spare = null;
        _surface = SKSurface.Create( info );
        Allocations++;
        Info = info;
        _phase = _surface is null ? Phase.Unallocated : Phase.Empty;
    }

    /// <summary>Releases the sharing snapshot before the surface is mutated, and returns the surface to paint.</summary>
    internal SKSurface BeginPaint( )
    {
        Require( _phase is Phase.Empty or Phase.Sealed or Phase.Shifted, nameof( BeginPaint ) );
        Image?.Dispose( );
        Image = null;
        _phase = Phase.Painting;

        return _surface!;
    }

    /// <summary>Seals the painted surface, or the shifted one whose strips are painted, into the snapshot that composition reads.</summary>
    internal void EndPaint( )
    {
        Require( _phase is Phase.Painting or Phase.Shifted, nameof( EndPaint ) );
        Image = _surface!.Snapshot( );
        _phase = Phase.Sealed;
    }

    /// <summary>Replaces the backdrop and disposes the previous one.</summary>
    internal void ReplaceBackdrop( SKImage? backdrop )
    {
        Backdrop?.Dispose( );
        Backdrop = backdrop;
    }

    /// <summary>
    /// Copies the pixels by whole device pixels into the spare surface, which becomes the raster. Two retained surfaces avoid both
    /// self-copy aliasing and a viewport-sized allocation per pan. The exposed strips must be painted before <see cref="EndPaint"/>.
    /// </summary>
    internal void Shift( SKImageInfo info, float dx, float dy )
    {
        Require( _phase is Phase.Sealed, nameof( Shift ) );
        var spare = Spare( info );
        spare.Canvas.DrawImage( Image, dx, dy, new SKSamplingOptions( ), _copy );
        Image!.Dispose( );
        Image = null;
        (_surface, _spare) = (_spare, _surface);
        _phase = Phase.Shifted;
    }

    /// <summary>Returns the discarded spare surface for the composer to paint a rebased view into, before <see cref="Promote"/>.</summary>
    internal SKSurface BeginRebase( SKImageInfo info )
    {
        Require( _phase is Phase.Sealed, nameof( BeginRebase ) );
        var spare = Spare( info );
        spare.Canvas.Discard( );
        _phase = Phase.Rebasing;

        return spare;
    }

    /// <summary>Makes the painted spare the raster of this view and seals it.</summary>
    internal void Promote( Viewport view )
    {
        Require( _phase is Phase.Rebasing, nameof( Promote ) );
        Image!.Dispose( );
        (_surface, _spare) = (_spare, _surface);
        Image = _surface!.Snapshot( );
        View = view;
        _phase = Phase.Sealed;
    }

    /// <summary>
    /// Drops the snapshot after a frame that threw, in whatever phase it left the raster: its pixels may be painted part way or moved without
    /// the view they show, so with nothing sealed the next frame paints all of them.
    /// </summary>
    internal void Abandon( )
    {
        Image?.Dispose( );
        Image = null;
        _phase = _surface is null ? Phase.Unallocated : Phase.Empty;
    }

    internal void MarkTransformed( )
    {
        Require( _phase is Phase.Sealed, nameof( MarkTransformed ) );
        Transformed = true;
    }

    /// <summary>Records that the raster is a sharp paint of this view at this device scale.</summary>
    internal void Settle( Viewport viewport, float scale )
    {
        Require( _phase is Phase.Sealed, nameof( Settle ) );
        View = viewport;
        Transformed = false;
        Scale = scale;
    }

    private SKSurface Spare( SKImageInfo info )
    {
        if ( _spare is null )
        {
            _spare = SKSurface.Create( info ) ?? throw new InvalidOperationException( "Unable to allocate the pan raster." );
            Allocations++;
        }

        return _spare;
    }

    /// <summary>Refuses a step its phase does not allow, before the step touches anything.</summary>
    private void Require( bool allowed, string step )
    {
        if ( !allowed )
        {
            throw new InvalidOperationException( $"{step} is out of order: the retained document raster is {_phase}." );
        }
    }

    public void Dispose( )
    {
        Image?.Dispose( );
        Backdrop?.Dispose( );
        _surface?.Dispose( );
        _spare?.Dispose( );
        _copy.Dispose( );
    }
}
