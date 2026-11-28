using System.Globalization;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Services.Processes;

/// <summary>One notification identity. Sends are serialized so even a burst waits for the first id before replacing it; each fails alone.</summary>
public sealed class ReplacingDesktopNotification( string helper = ProtocolNames.NotifySend,
    double timeoutSeconds = DesktopNotification.DefaultTimeoutSeconds, Action<WorkerNotice?>? completed = null )
{
    private readonly Lock _gate = new( );

    private Task _pending = Task.CompletedTask;

    private uint _id;

    private bool _plainOnly;

    public Task ShowAsync( string summary, string body, CancellationToken stop )
    {
        lock ( _gate )
        {
            _pending = ReplaceAfterAsync( _pending, summary, body, stop );

            return _pending;
        }
    }

    private async Task ReplaceAfterAsync( Task previous, string summary, string body, CancellationToken stop )
    {
        // An earlier send only orders this one: its cancellation or failure is its own caller's, and does not end this send.
        await previous.ConfigureAwait( ConfigureAwaitOptions.SuppressThrowing );

        var result = await DesktopNotification
            .ShowAsync( summary, body, stop, helper, _plainOnly ? null : _id, timeoutSeconds )
            .ConfigureAwait( false );

        if ( !_plainOnly && RejectedReplacementOption( result ) )
        {
            _plainOnly = true;
            var fallback = await DesktopNotification
                .ShowAsync( summary, body, stop, helper, timeoutSeconds: timeoutSeconds )
                .ConfigureAwait( false );
            completed?.Invoke( fallback.Feedback );

            return;
        }

        if ( result.Success && uint.TryParse( result.Text.Trim( ), NumberStyles.None, CultureInfo.InvariantCulture, out var id ) )
        {
            _id = id;
        }

        completed?.Invoke( result.Feedback );
    }

    internal static bool RejectedReplacementOption( ProcessResult result ) =>
        !result.Success && result.Failure is null &&
        (result.Error.Contains( "--print-id", StringComparison.Ordinal ) || result.Error.Contains( "--replace-id", StringComparison.Ordinal ));
}
