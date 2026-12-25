using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Rendering;
using SkiaSharp;

namespace SharpMarker.Desktop;

/// <summary>One output's composer, raster scale, pixel buffer and damage history. The scene stays with the interaction controller.</summary>
internal sealed class PreviewOutputPresentation( FrameComposer composer, float scale = 1 ) : IDisposable
{
    private Size2 _size;

    private bool _disposed;

    internal SKBitmap? Target { get; private set; }

    internal float Scale { get; private set; } = scale;

    internal SKBitmap RequireTarget( )
    {
        var target = Target;
        if ( target is null )
        {
            throw new InvalidOperationException( "Resize must create the target before rendering." );
        }

        return target;
    }

    internal bool MatchesRaster( Size2 size, float scale ) => Target is not null && _size == size && Scale == scale;

    /// <summary>Retires the old frame before owner callbacks resize the viewport. Nested work can observe the new scale without old pixels.</summary>
    internal void InvalidateRaster( float scale )
    {
        ObjectDisposedException.ThrowIf( _disposed, this );
        ReleaseTarget( );
        Scale = scale;
    }

    /// <summary>Whether an output of this logical size covers a device pixel each way at the composer's rounding, so it can have a raster.</summary>
    internal static bool HasRaster( Size2 size, float scale )
    {
        var (width, height) = TargetPixelSize.For( size, scale );

        return width >= 1 && height >= 1;
    }

    /// <summary>Sizes the raster at the composer's rounding. An output without a device pixel each way has no raster until it grows.</summary>
    internal void Resize( Size2 size, float scale )
    {
        ObjectDisposedException.ThrowIf( _disposed, this );
        if ( MatchesRaster( size, scale ) )
        {
            return;
        }

        InvalidateRaster( scale );
        if ( !HasRaster( size, scale ) )
        {
            return;
        }

        var (width, height) = TargetPixelSize.For( size, scale );
        Target = new( width, height, SKColorType.Bgra8888, SKAlphaType.Premul );
        Target.Erase( SKColors.Transparent );
        _size = size;
    }

    internal FrameResult Render( ImmutableArray<DisplayNode> scene, Viewport viewport )
    {
        ObjectDisposedException.ThrowIf( _disposed, this );
        var target = RequireTarget( );

        return composer.Render( target, scene, viewport, Scale );
    }

    internal bool HoldsImage( AssetId asset ) => composer.HoldsImage( asset );

    internal void InvalidateImages( AssetId? asset = null ) => composer.InvalidateImages( asset );

    public void Dispose( )
    {
        if ( _disposed )
        {
            return;
        }

        ReleaseTarget( );
        composer.Dispose( );
        _disposed = true;
    }

    private void ReleaseTarget( )
    {
        if ( Target is { } target )
        {
            composer.ReleaseTarget( target );
            target.Dispose( );
            Target = null;
        }
    }
}
