using Microsoft.Extensions.Logging;
using SharpMarker.Domain;
using SharpMarker.Foundation;
using SharpMarker.Services;
using SharpMarker.Services.Processes;

namespace SharpMarker.App;

internal sealed partial class ShowingLifecycle
{
    private sealed record QuestionOutputLookup( CancellationToken Lease, Task<(string? Name, Point2? Position)> Output );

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
            var name = overlay.QuestionOutputUnderPointer( );
            var outputLookup = name is null ? Task.Run( ( ) => FindQuestionPointer( lease ) ) : Task.FromResult<(string?, Point2?)>( (name, null) );
            _questionOutputLookup = lookup = new( lease, outputLookup );
            _ = WakeAfterQuestionPointer( outputLookup );
        }

        if ( !lookup.Output.IsCompleted )
        {
            return null;
        }

        var result = lookup.Output.Result;
        var output = result.Position is { } point ? overlay.QuestionOutputUnderPointer( point ) : result.Name;

        return output is not null ? overlay.PrepareQuestionOutput( output ) : false;
    }

    private async Task<(string? Name, Point2? Position)> FindQuestionPointer( CancellationToken lease )
    {
        try
        {
            var pointer = await new ActiveOutputLocator( _time )
                .FindPointerAsync( lease )
                .ConfigureAwait( false );

            return (null, pointer);
        }
        catch ( OperationCanceledException ) when ( lease.IsCancellationRequested )
        {
            return default;
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            _logger.LogWarning( error, "Pointer output lookup failed." );

            return default;
        }
    }

    private async Task WakeAfterQuestionPointer( Task lookup )
    {
        await lookup.ConfigureAwait( ConfigureAwaitOptions.SuppressThrowing );
        _completions.Post( new QuestionWake( ) );
    }
}
