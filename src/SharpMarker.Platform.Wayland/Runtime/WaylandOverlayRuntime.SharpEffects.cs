using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;

namespace SharpMarker.Platform.Wayland;

public sealed partial class WaylandOverlayRuntime
{
    public bool IsSharp => !_capture.Suppressed &&
                           Toolbar.Mapped &&
                           !Toolbar.Surface.Frames.IsAwaitingFrameCallback &&
                           Toolbar.Composer.IsSharp( _controller.State.Viewport, _controller.Build( ) );

    public (CacheUsage Paths, CacheUsage Images, CacheUsage Text, CacheUsage Fonts, CacheUsage PressureRasters) CacheUsage =>
        Toolbar.Composer.CacheUsage;

    private readonly List<Effect> _sharpEffects = [];

    private void RequireSharpFrame( Effect effect )
    {
        _controller.SettleView( );
        _sharpEffects.Add( effect );
        RequestFrame( );
    }

    private void DeliverSharpEffects( )
    {
        if ( _sharpEffects.Count == 0 ||
             !Toolbar.Mapped ||
             Toolbar.Surface.Frames.IsAwaitingFrameCallback ||
             !Toolbar.Composer.IsSharp( _controller.State.Viewport, _controller.Build( ) ) )
        {
            return;
        }

        while ( _sharpEffects.Count > 0 )
        {
            var effect = _sharpEffects[0];
            _sharpEffects.RemoveAt( 0 );
            _effects( effect );
            RequestFrame( );
        }
    }

    private static OperationId? SharpOperation( Effect effect ) => effect switch
    {
        CaptureScreen capture => capture.Operation,
        ExportCanvas export => export.Operation,
        StartReviewPreparation review => review.Operation,
        _ => null
    };
}
