using System.Diagnostics.CodeAnalysis;
using SharpMarker.Config;
using SharpMarker.Interaction.Localization;
using SharpMarker.Services.Processes;
using ServicesTokens = global::SharpMarker.Services;

namespace SharpMarker.App;

/// <summary>
/// Tells the desktop that a launch which opens the overlay by itself failed. A key binding starts such a launch, so nobody sees what it
/// writes. On a terminal the error is already in view, and nothing is sent.
/// </summary>
internal static class StartupFailure
{
    /// <summary>Whether <paramref name="options"/> open the overlay in this process, as <c>--active</c> and <c>--freeze</c> do without the daemon.</summary>
    internal static bool Concerns( [NotNullWhen( true )] LaunchOptions? options ) =>
        options is { Daemon: false, Control: null } and ({ Active: true } or { Freeze: true });

    /// <summary>Tells a failure from before the application existed, and waits for the notifier, which has a limit of its own.</summary>
    internal static void Tell( LaunchOptions options, string message )
    {
        var text = ApplicationLanguages.Shipped
            .ForLaunch( options.Language )
            .Resolve( UiLanguageNames.Automatic ).Text.Services;

        TellAsync( text.StartupFailureTitle, message, ServicesTokens.ProtocolNames.NotifySend, DesktopNotification.DefaultTimeoutSeconds )
            .GetAwaiter( )
            .GetResult( );
    }

    internal static Task TellAsync( string title, string message, string notifier, double timeoutSeconds )
    {
        if ( !Console.IsErrorRedirected )
        {
            return Task.CompletedTask;
        }

        return StartupFailureNotification.ShowAsync( title, message, CancellationToken.None, notifier, timeoutSeconds );
    }
}
