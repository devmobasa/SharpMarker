using Avalonia;
using Avalonia.Rendering;

namespace SharpMarker.AvaloniaHost;

/// <summary>Avalonia.Native 12.2.0 constructs its compositor before platform setup callbacks. Select its clock at lookup.</summary>
internal sealed class ManagedRenderServices( IAvaloniaDependencyResolver services, Func<IRenderLoop>? createLoop = null ) : IAvaloniaDependencyResolver
{
    private IRenderLoop? _loop;

    public object? GetService( Type type )
    {
        if ( type == typeof( IRenderLoop ) )
        {
            _loop ??= CreateLoop( );

            return _loop;
        }

        return services.GetService( type );
    }

    private IRenderLoop CreateLoop( )
    {
        if ( createLoop is not null )
        {
            return createLoop( );
        }

        return RenderLoop.FromTimer( new DefaultRenderTimer( FramesPerSecond ) );
    }

    internal const int FramesPerSecond = 120;
}
