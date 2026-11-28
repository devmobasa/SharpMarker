namespace SharpMarker.Proofs;

/// <summary>A held peek advances only after its pointer and UI observations complete, on one acknowledged keyboard.</summary>
internal static class BoardPeekSteps
{
    public static async Task Run( Func<string, CancellationToken, Task> send, Func<Task> choosePage, Func<Task> verifyArrow, CancellationToken cancellation )
    {
        try
        {
            await send( "down F3", cancellation )
                .ConfigureAwait( false );

            await choosePage( )
                .ConfigureAwait( false );

            await send( "down Right", cancellation )
                .ConfigureAwait( false );

            await send( "up Right", cancellation )
                .ConfigureAwait( false );

            await verifyArrow( )
                .ConfigureAwait( false );
        }
        finally
        {
            // A cancelled or failed observation must not strand F3 or an unacknowledged Right press.
            await send( "release", CancellationToken.None )
                .ConfigureAwait( false );
        }
    }
}
