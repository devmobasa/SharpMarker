using System.Text.Json.Nodes;

namespace SharpMarker.Tooling;

public static class MeasurementRetry
{
    public static async Task Run( string folder, Func<string, CancellationToken, Task> run, CancellationToken cancellation = default )
    {
        if ( Directory.Exists( folder ) )
        {
            Directory.Move( folder, Unused( folder, LocalNames.Interrupted ) );
        }

        for ( var attempt = 1; attempt <= 2; attempt++ )
        {
            cancellation.ThrowIfCancellationRequested( );
            Directory.CreateDirectory( folder );
            try
            {
                await run( folder, cancellation )
                    .ConfigureAwait( false );

                return;
            }
            catch ( PointerBarrierTimeout error )
            {
                var receipt = new JsonObject { [PropertyNames.Attempt] = attempt, [PropertyNames.Reason] = error.Message };
                await File
                    .WriteAllTextAsync( Path.Combine( folder, LocalNames.FailedAttemptJson ), receipt.ToJsonString( ) + "\n", cancellation )
                    .ConfigureAwait( false );

                if ( attempt == 2 )
                {
                    throw;
                }

                Directory.Move( folder, Unused( folder, LocalNames.FailedAttempt ) );
                Console.WriteLine( "Input barrier timed out; failed receipts retained. Retrying this run once." );
            }
        }
    }

    private static string Unused( string folder, string suffix )
    {
        var index = 1;
        while ( Directory.Exists( folder + suffix + index ) || File.Exists( folder + suffix + index ) )
        {
            index++;
        }

        return folder + suffix + index;
    }
}

file static class LocalNames
{
    internal const string FailedAttempt = ".failed-attempt-";

    internal const string FailedAttemptJson = "failed-attempt.json";

    internal const string Interrupted = ".interrupted-";
}
