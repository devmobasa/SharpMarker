using SharpMarker.Services.Integration;
using SharpMarker.Services.Processes;
using SharpMarker.Services.Updates;
using ConfigTokens = global::SharpMarker.Config;
using ServicesTokens = global::SharpMarker.Services;

namespace SharpMarker.App;

/// <summary>
/// The programs and the desktop connection the application reaches outside itself: git for the source update check, the notifier, the
/// release folder that records its checkout, the release feed's network client, the session bus tray links open through, and the desktop
/// helper they and the capture folder fall back to. The application is given them, so tests stand in for each.
/// </summary>
internal sealed record DesktopTools( string Git, string Notifier, string UpdateBundle, string? DesktopBus, DesktopHelper Helper )
{
    private const string GitProgram = "git";

    /// <summary>Makes the client the update check asks the release feed through; tests stand in for the network.</summary>
    public Func<HttpClient> UpdateHttp { get; init; } = ReleaseFeedClient.CreateHttpClient;

    /// <summary>The notifier's process budget; stand-in helpers use a generous budget in logic tests.</summary>
    public double NotificationTimeoutSeconds { get; init; } = DesktopNotification.DefaultTimeoutSeconds;

    public Func<string, CancellationToken, Task<ShortcutSetup>> DetectShortcutSetup { get; init; } = ShortcutSetup.DetectAsync;

    /// <summary>The real ones, for this process.</summary>
    public static DesktopTools ForThisProcess( ) => new( GitProgram, ServicesTokens.ProtocolNames.NotifySend, AppContext.BaseDirectory,
        Environment.GetEnvironmentVariable( ConfigTokens.EnvironmentNames.DBUSSESSIONBUSADDRESS ), DesktopHelper.ForThisProcess( ) );
}
