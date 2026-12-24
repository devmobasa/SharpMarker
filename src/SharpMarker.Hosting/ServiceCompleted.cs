using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Hosting;

/// <summary>A completion owns its typed result until the owner takes it, including queue-close and stale-drop paths.</summary>
public sealed record ServiceCompleted : OwnerResult
{
    private OperationCompletion? _completion;

    public OperationId Operation { get; }

    public ServiceCompleted( OperationId operation, OperationCompletion completion )
    {
        Operation = operation;
        _completion = completion;
    }

    public OperationCompletion Take( )
    {
        var completion = Interlocked.Exchange( ref _completion, null );
        if ( completion is null )
        {
            throw new InvalidOperationException( "Completion already consumed" );
        }

        return completion;
    }

    public override void Dispose( ) => Interlocked
        .Exchange( ref _completion, null )
        ?.Dispose( );
}
