namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewCanvas
{
    private readonly IPreviewComposition _sampleComposition;

    private async Task PrepareSampleFrameAsync( CancellationToken stop )
    {
        _session.CheckOwner( );
        stop.ThrowIfCancellationRequested( );
        RequireSampleFrame( );
        var epoch = _presentationEpoch;
        _session.Controller.SettleVisualTransitions( );
        Present( epoch );
        RequireSampleFrame( );

        // Composition/copy alone is not a shown frame. Keep the overlay and its input mode throughout the acknowledgement.
        await _sampleComposition
            .RenderedAsync( this )
            .WaitAsync( stop );
        stop.ThrowIfCancellationRequested( );
        RequireSampleFrame( );
        if ( epoch != _presentationEpoch )
        {
            throw new OperationCanceledException( stop );
        }
    }

    private void RequireSampleFrame( )
    {
        if ( _disposed || _paused || !IsEffectivelyVisible || Bounds.Width <= 0 || Bounds.Height <= 0 )
        {
            throw new InvalidOperationException( "The drawing canvas has no shown frame to sample." );
        }
    }
}
