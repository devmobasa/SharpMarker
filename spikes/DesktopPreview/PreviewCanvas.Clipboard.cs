using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewCanvas
{
    private readonly IPreviewClipboard _clipboard;

    private void StartClipboard( OperationRequest request ) => _ = RunClipboardEffect( request );

    internal Task RunClipboardEffect( OperationRequest request ) => _session.RunOperation( request, token => PerformClipboardAsync( request, token ) );

    private async Task<OperationCompletion> PerformClipboardAsync( OperationRequest request, CancellationToken cancellationToken )
    {
        if ( request is ColorClipboardRead )
        {
            var color = await _clipboard
                .ReadAsync( cancellationToken )
                .WaitAsync( TimeSpan.FromSeconds( ClipboardTimeoutSeconds ), cancellationToken );

            return OperationCompletion.Of( color ?? "" );
        }

        if ( request is ClipboardWrite colorWrite )
        {
            await _clipboard
                .WriteAsync( colorWrite.Text, cancellationToken )
                .WaitAsync( TimeSpan.FromSeconds( ClipboardTimeoutSeconds ), cancellationToken );

            return OperationCompletion.Of( new OperationMessage( string.Empty ) );
        }

        if ( request is ReadTextClipboard read )
        {
            var text = await _clipboard
                .ReadAsync( cancellationToken )
                .WaitAsync( TimeSpan.FromSeconds( ClipboardTimeoutSeconds ), cancellationToken );

            return string.IsNullOrEmpty( text )
                ? read.Fail( WorkerNoticeId.ClipboardTextMissing )
                : OperationCompletion.Of( new TextPaste( read.Generation, read.Revision, text ) );
        }

        if ( request is TextClipboardWrite write )
        {
            await _clipboard
                .WriteAsync( write.Text, cancellationToken )
                .WaitAsync( TimeSpan.FromSeconds( ClipboardTimeoutSeconds ), cancellationToken );

            return OperationCompletion.Of( write.Completion );
        }

        throw new InvalidOperationException( "Unsupported text clipboard request." );
    }

    private const int ClipboardTimeoutSeconds = 5;

    internal Task WriteTextAsync( string text, CancellationToken stop ) => _clipboard.WriteAsync( text, stop );

    internal string DescribeRendering( )
    {
        var backend = BackendRendered.IsCompletedSuccessfully ? BackendRendered.Result : "unknown (no native frame observed)";

        return "Rendering backend: " + backend;
    }
}
