using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SharpMarker.Config;

namespace SharpMarker.DesktopPreview;

// Only this independent diagnostic runs on Avalonia's render thread. It never sees the controller, composer or their mutable Skia objects.
internal sealed class BackendProbe( Rect bounds, TaskCompletionSource<string>? rendered = null ) : ICustomDrawOperation
{
    public Rect Bounds => bounds;

    public bool HitTest( Point point ) => false;

    public bool Equals( ICustomDrawOperation? other ) => ReferenceEquals( this, other );

    public void Dispose( )
    {
    }

    public void Render( ImmediateDrawingContext context )
    {
        if ( rendered?.Task.IsCompleted == true )
        {
            return;
        }

        var feature = context.TryGetFeature<ISkiaSharpApiLeaseFeature>( );
        if ( feature is null )
        {
            Console.WriteLine( MacPreviewProtocol.BackendPrefix + "unknown (Skia lease unavailable)" );

            return;
        }

        using var lease = feature.Lease( );
        var backend = lease.GrContext?.Backend.ToString( ) ?? "Software";
        Console.WriteLine( MacPreviewProtocol.BackendPrefix + backend );
        rendered?.TrySetResult( backend );
    }
}
