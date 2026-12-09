using Microsoft.Extensions.Logging;
using SharpMarker.Domain;
using SharpMarker.Services;
using SharpMarker.Services.Processes;

namespace SharpMarker.App;

internal sealed partial class ShowingLifecycle
{
    private sealed record QuestionOutputLookup( CancellationToken Lease, Task<Point2?> Pointer );

    private QuestionOutputLookup? _questionOutputLookup;

    private void AdvanceQuestion( )
    {
        if ( _questions is not { } questions )
        {
            return;
        }

        questions.Advance( State.QuestionStatus, _host.Config.Daemon.AllowRemoteControl, PrepareQuestionOutput );
        if ( !questions.IsLocatingOutput )
        {
            _questionOutputLookup = null;
        }
    }

    private bool? PrepareQuestionOutput( CancellationToken lease )
    {
        if ( Overlay is not { } overlay || _controller.State.ConnectedOutputCount <= 1 )
        {
            return true;
        }

        var lookup = _questionOutputLookup;
        if ( lookup is null || lookup.Lease != lease )
        {
            if ( overlay.QuestionOutputUnderPointer( ) is { } pointed )
            {
                return overlay.PrepareQuestionOutput( pointed );
            }

            var pointer = Task.Run( ( ) => FindQuestionPointer( lease ) );
            _questionOutputLookup = lookup = new( lease, pointer );
            _ = WakeAfterQuestionPointer( pointer );
        }

        if ( !lookup.Pointer.IsCompleted )
        {
            return null;
        }

        var output = lookup.Pointer.Result is { } point ? overlay.QuestionOutputUnderPointer( point ) : null;

        return output is not null ? overlay.PrepareQuestionOutput( output ) : false;
    }

    private async Task<Point2?> FindQuestionPointer( CancellationToken lease )
    {
        try
        {
            return await new ActiveOutputLocator( )
                .FindPointerAsync( lease )
                .ConfigureAwait( false );
        }
        catch ( OperationCanceledException ) when ( lease.IsCancellationRequested )
        {
            return null;
        }
        catch ( Exception error ) when ( !FailurePolicy.IsOutOfMemory( error ) )
        {
            _logger.LogWarning( error, "Pointer output lookup failed." );

            return null;
        }
    }

    private async Task WakeAfterQuestionPointer( Task lookup )
    {
        await lookup.ConfigureAwait( ConfigureAwaitOptions.SuppressThrowing );
        _completions.Post( new QuestionWake( ) );
    }
}
