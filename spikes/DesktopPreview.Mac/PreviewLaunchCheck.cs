using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using SharpMarker.Config;

namespace SharpMarker.DesktopPreview;

/// <summary>
/// The launch check's end: once the normally composed panel has opened, finished its recovery and shortcut setup and drawn a frame on its
/// own render target, the app says the panel is ready and quits as a person would. Any failure ends the app with exit code 1.
/// </summary>
internal static class PreviewLaunchCheck
{
    internal static async Task FinishAsync( Task recovery, Task shortcuts, PreviewPanel panel, Action<int> stop )
    {
        try
        {
            await recovery;
            await shortcuts;
            await DrawnAsync( panel );
            Console.WriteLine( MacPreviewProtocol.LaunchReady );

            await panel.RequestQuitAsync( );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            Console.Error.WriteLine( error );
            stop( FailedExitCode );
        }
    }

    /// <summary>Lays a one-pixel probe over the panel's content and waits until the panel's render target really draws it.</summary>
    private static async Task DrawnAsync( PreviewPanel panel )
    {
        var layer = panel.Content is Visual content ? AdornerLayer.GetAdornerLayer( content ) : null;
        if ( layer is null )
        {
            throw new InvalidOperationException( "The panel has no adorner layer for the draw probe." );
        }

        var probe = new DrawProbe( );
        layer.Children.Add( probe );
        try
        {
            await probe.Drawn.WaitAsync( TimeSpan.FromSeconds( DrawTimeoutSeconds ) );
        }
        finally
        {
            layer.Children.Remove( probe );
        }
    }

    /// <summary>A control whose drawing only completes on a real Skia surface, which the backend probe needs.</summary>
    private sealed class DrawProbe : Control
    {
        private readonly TaskCompletionSource<string> _drawn = new( TaskCreationOptions.RunContinuationsAsynchronously );

        internal DrawProbe( )
        {
            Width = 1;
            Height = 1;
            IsHitTestVisible = false;
        }

        internal Task<string> Drawn => _drawn.Task;

        public override void Render( DrawingContext context ) => context.Custom( new BackendProbe( new Rect( Bounds.Size ), _drawn ) );
    }

    private const int FailedExitCode = 1;

    private const int DrawTimeoutSeconds = 10;
}
