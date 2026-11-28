using System.Globalization;
using System.Security;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Services.Processes;

/// <summary>A best-effort desktop notification for news that arrives while no overlay is shown.</summary>
public static class DesktopNotification
{
    public const double DefaultTimeoutSeconds = 1;

    public static async Task<ProcessResult> ShowAsync( string summary, string body, CancellationToken cancellationToken,
        string helper = ProtocolNames.NotifySend, uint? replacesId = null, double timeoutSeconds = DefaultTimeoutSeconds )
    {
        var result = await new ProcessRunner( ).RunAsync( helper, Arguments( summary, body, replacesId ),
            new( TimeSpan.FromSeconds( timeoutSeconds ), OutputBytes: 4096, ErrorBytes: 1024, Lifetime: ChildLifetime.Owned ),
            cancellationToken: cancellationToken )
            .ConfigureAwait( false );
        if ( result.ExecutableMissing )
        {
            return result with { Feedback = new FixedWorkerNotice( WorkerNoticeId.NotificationHelperMissing ) };
        }

        return result;
    }

    private static string[] Arguments( string summary, string body, uint? replacesId )
    {
        var escaped = SecurityElement.Escape( body ) ?? "";
        if ( replacesId is { } id )
        {
            return ["--app-name=Wayscriber", "--print-id", "--replace-id=" + id.ToString( CultureInfo.InvariantCulture ), summary, escaped];
        }

        return ["--app-name=Wayscriber", summary, escaped];
    }
}
