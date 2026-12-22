using System.Security;

namespace SharpMarker.Services.Processes;

/// <summary>Best-effort notification before an overlay exists; stderr remains the fallback.</summary>
public static class StartupFailureNotification
{
    public static Task<ProcessResult> ShowAsync( string title, string message, CancellationToken cancellationToken,
        string helper = ProtocolNames.NotifySend, double timeoutSeconds = DesktopNotification.DefaultTimeoutSeconds ) =>
        new ProcessRunner( ).RunAsync( helper,
            ["--app-name=Wayscriber", "--urgency=critical", title, SecurityElement.Escape( message ) ?? ""],
            new( TimeSpan.FromSeconds( timeoutSeconds ), OutputBytes: 4096, ErrorBytes: 1024, Lifetime: ChildLifetime.Owned ),
            cancellationToken: cancellationToken );
}
