using System.Text;
using SharpMarker.Config;
using SharpMarker.Services.Clipboard;
using SharpMarker.Services.Images;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.App;

/// <summary>
/// <c>wayscriber --about</c>: the bundled About window for the executable that was invoked. It starts no overlay, takes no
/// daemon or profile lock and reads no user state, so it also works beside a running daemon of an older build.
/// </summary>
internal static class AboutLauncher
{
    /// <summary>Waits until the window closes. Returns 0 then, or 1 with the reason on <paramref name="error"/>.</summary>
    /// <param name="time">The clock the default clipboard measures its budget on.</param>
    /// <param name="clipboard">Keeps text the window still owned when it closed; the system <c>wl-copy</c> by default.</param>
    internal static async Task<int> RunAsync( string companionDirectory, TextWriter error, TimeProvider time, CancellationToken stop,
        ClipboardService? clipboard = null, string language = UiLanguageNames.English )
    {
        var command = CompanionBundle.Command( companionDirectory, [.. AppBuild.AboutArguments, UiLanguageNames.Argument, language] );
        if ( command is null )
        {
            await error
                .WriteLineAsync( "About is unavailable: the Configurator companion is missing from " +
                                 companionDirectory +
                                 ConfigTokens.StorageNames.CurrentDirectory )
                .ConfigureAwait( false );

            return 1;
        }

        var result = await new ConfiguratorRunner( CompanionWording.About )
            .RunAsync( command, stop )
            .ConfigureAwait( false );

        var failure = result.Failure;
        if ( failure is null )
        {
            failure = await AboutClipboard
                .KeepAsync( clipboard ?? new( time ), result.ClipboardText, stop )
                .ConfigureAwait( false );
        }

        if ( failure is null )
        {
            return 0;
        }

        await error
            .WriteLineAsync( failure.Diagnostic )
            .ConfigureAwait( false );

        return 1;
    }
}
