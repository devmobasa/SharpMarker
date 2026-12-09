using System.Runtime.InteropServices;
using SharpMarker.Interaction.Canvas;
using SkiaSharp;

namespace SharpMarker.Rendering;

internal sealed class ProfileComposite
{
    private const uint AlphaAndGreenMask = 0xff00ff00;

    private const uint ComponentMask = 0xff;

    private const int RedShift = 16;

    private uint[] _profileBaseline = [];

    internal void Clear( ) => _profileBaseline = [];

    /// <summary>A band of damaged rows and one span of damaged pixels across them, in device pixels, right and bottom excluded.</summary>
    private readonly record struct PixelRun( int Top, int Bottom, int Left, int Right );

    /// <summary>The damage as disjoint pixel runs, worked out again for each pass and kept to reuse.</summary>
    private readonly List<PixelRun> _profileRuns = [];

    private readonly List<int> _profileEdges = [];

    private readonly List<(int Left, int Right)> _profileSpans = [];

    /// <summary>Canvas pixels are finished before UI chrome; UI-only mapping compares against that unmodified baseline.</summary>
    internal void BeforeChrome( SKCanvas canvas, SKBitmap? target, DamageRegions damage, InkColors colors )
    {
        if ( target is null || colors.Mapping is not { IsEmpty: false } )
        {
            return;
        }

        canvas.Flush( );
        if ( colors.ApplyToCanvas && !colors.ApplyToUi )
        {
            RemapProfile( target, damage, colors, false );
        }
        else if ( colors.ApplyToUi && !colors.ApplyToCanvas )
        {
            KeepProfileBaseline( target, damage );
        }
    }

    /// <summary>Keeps the damaged pixels as the canvas left them, the only ones the chrome pass may change and the UI mapping compares.</summary>
    private void KeepProfileBaseline( SKBitmap target, DamageRegions damage )
    {
        var pixels = ProfilePixels( target );
        if ( _profileBaseline.Length < pixels.Length )
        {
            _profileBaseline = new uint[pixels.Length];
        }

        var stride = target.RowBytes / sizeof( uint );
        foreach ( var run in ProfileRuns( damage ) )
        {
            for ( var y = run.Top; y < run.Bottom; y++ )
            {
                var start = y * stride + run.Left;
                pixels
                    .Slice( start, run.Right - run.Left )
                    .CopyTo( _profileBaseline.AsSpan( start ) );
            }
        }
    }

    internal void AfterChrome( SKCanvas canvas, SKBitmap? target, DamageRegions damage, InkColors colors )
    {
        if ( target is null || colors.Mapping is not { IsEmpty: false } || !colors.ApplyToUi )
        {
            return;
        }

        canvas.Flush( );
        RemapProfile( target, damage, colors, !colors.ApplyToCanvas );
    }

    /// <summary>
    /// Remap the damage's disjoint pixel runs once, so overlapping damage and chained mappings never remap a pixel twice. Runs of equal pixels
    /// are the usual case, so the last pixel mapped is remembered.
    /// </summary>
    private void RemapProfile( SKBitmap target, DamageRegions damage, InkColors colors, bool changedOnly )
    {
        var mapping = colors.Mapping!;
        var pixels = ProfilePixels( target );
        var stride = target.RowBytes / sizeof( uint );
        var rgba = target.ColorType == SKColorType.Rgba8888;
        var known = false;
        var source = 0u;
        var mapped = 0u;
        foreach ( var run in ProfileRuns( damage ) )
        {
            for ( var y = run.Top; y < run.Bottom; y++ )
            {
                for ( var index = y * stride + run.Left; index < y * stride + run.Right; index++ )
                {
                    var pixel = pixels[index];
                    if ( changedOnly && pixel == _profileBaseline[index] )
                    {
                        continue;
                    }

                    if ( !known || pixel != source )
                    {
                        known = true;
                        source = pixel;
                        mapped = rgba ? SwapRedBlue( mapping.Remap( SwapRedBlue( pixel ) ) ) : mapping.Remap( pixel );
                    }

                    pixels[index] = mapped;
                }
            }
        }

        target.NotifyPixelsChanged( );
    }

    /// <summary>
    /// The damage as disjoint pixel runs: the rows between rectangle edges in bands, each band with the merged spans of the rectangles that
    /// cover it. A pixel is damaged where a rectangle reaches over its top left corner, within the damage's whole-pixel bounds.
    /// </summary>
    private List<PixelRun> ProfileRuns( DamageRegions damage )
    {
        _profileRuns.Clear( );
        if ( damage.Bounds is not { } bounds )
        {
            return _profileRuns;
        }

        var limits = new PixelRun( ( int ) bounds.Top, ( int ) bounds.Bottom, ( int ) bounds.Left, ( int ) bounds.Right );
        _profileEdges.Clear( );
        foreach ( var rect in damage.Rectangles )
        {
            _profileEdges.Add( Covered( rect.Top, limits.Top, limits.Bottom ) );
            _profileEdges.Add( Covered( rect.Bottom, limits.Top, limits.Bottom ) );
        }

        _profileEdges.Sort( );
        for ( var edge = 1; edge < _profileEdges.Count; edge++ )
        {
            if ( _profileEdges[edge - 1] < _profileEdges[edge] )
            {
                AddBandRuns( damage, limits, _profileEdges[edge - 1], _profileEdges[edge] );
            }
        }

        return _profileRuns;
    }

    /// <summary>Adds the merged spans of the rectangles that cover the rows from <paramref name="top"/> to <paramref name="bottom"/>.</summary>
    private void AddBandRuns( DamageRegions damage, PixelRun limits, int top, int bottom )
    {
        _profileSpans.Clear( );
        foreach ( var rect in damage.Rectangles )
        {
            var left = Covered( rect.Left, limits.Left, limits.Right );
            var right = Covered( rect.Right, limits.Left, limits.Right );
            if ( Covered( rect.Top, limits.Top, limits.Bottom ) <= top && Covered( rect.Bottom, limits.Top, limits.Bottom ) >= bottom && left < right )
            {
                _profileSpans.Add( (left, right) );
            }
        }

        _profileSpans.Sort( );
        var index = 0;
        while ( index < _profileSpans.Count )
        {
            var (left, right) = _profileSpans[index++];
            while ( index < _profileSpans.Count && _profileSpans[index].Left <= right )
            {
                right = Math.Max( right, _profileSpans[index++].Right );
            }

            _profileRuns.Add( new( top, bottom, left, right ) );
        }
    }

    /// <summary>The first whole pixel at or after <paramref name="edge"/>, within the limits.</summary>
    private static int Covered( float edge, int low, int high ) => Math.Clamp( ( int ) MathF.Ceiling( edge ), low, high );

    internal static uint SwapRedBlue( uint pixel )
    {
        var kept = pixel & AlphaAndGreenMask;
        var red = (pixel & ComponentMask) << RedShift;
        var blue = pixel >> RedShift & ComponentMask;

        return kept | red | blue;
    }

    private static Span<uint> ProfilePixels( SKBitmap bitmap ) => MemoryMarshal.Cast<byte, uint>( bitmap.GetPixelSpan( ) );
}
