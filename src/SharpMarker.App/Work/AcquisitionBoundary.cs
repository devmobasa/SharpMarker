using SharpMarker.Interaction.Input;

namespace SharpMarker.App;

internal sealed record AcquisitionBoundary( OperationId Operation, bool Interactive ) : OwnerResult
{
    internal TaskCompletionSource Acknowledged { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

    private bool _transferred;

    internal TaskCompletionSource TransferAcknowledgement( )
    {
        _transferred = true;

        return Acknowledged;
    }

    public override void Dispose( )
    {
        if ( !_transferred )
        {
            Acknowledged.TrySetCanceled( );
        }
    }
}
