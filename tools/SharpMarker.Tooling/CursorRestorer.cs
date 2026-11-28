using System.Text.Json.Nodes;
using static SharpMarker.Tooling.ReceiptValues;

namespace SharpMarker.Tooling;

public static class CursorRestorer
{
    public static async Task<JsonObject> Restore( CursorTarget target, double globalX, double globalY,
        Func<CursorTarget, CancellationToken, Task<CommandResult>> warp, Func<CancellationToken, Task<JsonObject>> position,
        CancellationToken cancellation = default )
    {
        var attempts = new JsonArray( );
        var restored = false;
        for ( var attempt = 1; attempt <= 3; attempt++ )
        {
            var record = new JsonObject { [PropertyNames.Attempt] = attempt };
            try
            {
                cancellation.ThrowIfCancellationRequested( );
                var command = await warp( target, cancellation )
                    .ConfigureAwait( false );

                record[LocalNames.HelperExitCode] = command.ExitCode;
                if ( command.ExitCode == 0 )
                {
                    var actual = await position( cancellation )
                        .ConfigureAwait( false );

                    record[LocalNames.Cursor] = actual.DeepClone( );
                    restored = Math.Abs( Number( actual[PropertyNames.X] ) - globalX ) <= 2 && Math.Abs( Number( actual[PropertyNames.Y] ) - globalY ) <= 2;
                }
            }
            catch ( Exception error ) when ( error is IOException or TimeoutException or OperationCanceledException )
            {
                record[LocalNames.Error] = error.Message;
            }

            attempts.Add( record );
            if ( restored || cancellation.IsCancellationRequested )
            {
                break;
            }
        }

        return new( ) { [PropertyNames.Output] = target.Output, [PropertyNames.Restored] = restored, [LocalNames.Attempts] = attempts };
    }
}

file static class LocalNames
{
    internal const string Attempts = "attempts";

    internal const string Cursor = "cursor";

    internal const string Error = "error";

    internal const string HelperExitCode = "helper_exit_code";
}
