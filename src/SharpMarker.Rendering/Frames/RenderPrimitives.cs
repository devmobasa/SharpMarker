using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering;

/// <summary>
/// What one painter's native caches may hold, in bytes: built paths, decoded images, and committed pressure strokes kept as images of the
/// output they are painted on. A pressure budget of 0 fills pressure ink directly every time.
/// </summary>
public sealed record RenderBudgets( long Paths = 4 * 1024 * 1024, long Images = 128 * 1024 * 1024, long PressureRasters = RenderBudgets.PressureRasterBytes )
{
    /// <summary>The pressure images one output keeps: about eight full-screen images at 1920 by 1080, or two at 3840 by 2160.</summary>
    public const long PressureRasterBytes = 64L * 1024 * 1024;
}


public readonly record struct CacheUsage( int Entries, long Bytes );

internal sealed class RenderOwner
{
    private readonly int _thread = Environment.CurrentManagedThreadId;

    private bool _disposed;

    internal void Check( )
    {
        ObjectDisposedException.ThrowIf( _disposed, this );
        if ( _thread != Environment.CurrentManagedThreadId )
        {
            throw new InvalidOperationException( "A native rendering context belongs to its creating thread." );
        }
    }

    internal void Dispose( )
    {
        if ( _disposed )
        {
            return;
        }

        Check( );
        _disposed = true;
    }
}

internal static class RenderPrimitives
{
    internal static SKRect Rect( Rect2 value ) => new( value.Left, value.Top, value.Right, value.Bottom );

    internal static SKColor Color( Rgba value, float opacity = 1 ) => new( value.R, value.G, value.B,
        ( byte ) Math.Clamp( MathF.Round( value.A * opacity ), 0, 255 ) );

    internal static SKPoint Point( Point2 value ) => new( value.X, value.Y );
}

/// <summary>Unwinds nested saves too when a paint throws. Each reused canvas must leave a call with its original clip and matrix.</summary>
internal readonly struct CanvasScope : IDisposable
{
    private readonly SKCanvas _canvas;

    private readonly int _count;

    internal CanvasScope( SKCanvas canvas )
    {
        _canvas = canvas;
        _count = canvas.SaveCount;
        canvas.Save( );
    }

    public void Dispose( ) => _canvas.RestoreToCount( _count );
}
