using SharpMarker.App;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

internal static class TestDesktopTools
{
    // An inert executable is also safe for callers that do not inspect notifications.
    private const string InertHelper = "/usr/bin/true";

    private const double HelperTimeoutSeconds = 30;

    internal static DesktopTools Create( string bus = DesktopSessionIsolation.DeadAddress ) =>
        new( "git", InertHelper, AppContext.BaseDirectory, bus, new DesktopHelper( InertHelper ) ) { NotificationTimeoutSeconds = HelperTimeoutSeconds };
}
