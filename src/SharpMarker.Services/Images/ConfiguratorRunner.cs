using SharpMarker.Config;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Processes;

namespace SharpMarker.Services.Images;

/// <summary>Which companion window runs and how its results are worded: Settings or About.</summary>
public enum CompanionKind
{
    Settings, About
}

public static class CompanionWording
{
    public const CompanionKind Settings = CompanionKind.Settings;

    public const CompanionKind About = CompanionKind.About;
}

/// <summary>How a companion window ended: an error to show, or success with any clipboard text it handed back.</summary>
/// <param name="Failure">The structured failure, or null when the window opened and closed normally.</param>
/// <param name="ClipboardText">Text the window still owned on the clipboard as it closed, for its owner to keep there.</param>
public sealed record CompanionResult( WorkerNotice? Failure, string? ClipboardText = null );

/// <summary>The companion has a bounded startup, then waits for its owner without a human deadline.</summary>
/// <param name="wording">The companion window and its lifetime policy; Settings by default.</param>
/// <param name="startupDeadline">How long the companion may take to report that its window is ready; ten seconds by default.</param>
/// <param name="runner">The host's process adapter; Linux uses the ordinary owned-helper runner by default.</param>
public sealed class ConfiguratorRunner( CompanionKind wording = CompanionKind.Settings, TimeSpan? startupDeadline = null,
    Func<Stream, CancellationToken, Task>? feed = null, Action<string>? receivedLine = null, IProcessRunner? runner = null,
    ChildLifetime? childLifetime = null )
{

    public async Task<CompanionResult> RunAsync( HelperCommand command, CancellationToken stop )
    {
        using var received = new MemoryStream( );
        var offset = 0;

        var becameReady = false;

        bool Ready( ReadOnlyMemory<byte> bytes )
        {
            received.Write( bytes.Span );
            var buffer = received.GetBuffer( );
            for ( var index = offset; index < received.Length; index++ )
            {
                if ( buffer[index] != '\n' )
                {
                    continue;
                }

                var line = System.Text.Encoding.UTF8.GetString( buffer, offset, index - offset );
                receivedLine?.Invoke( line );
                var message = PngPickerProtocol.Read( line );
                offset = index + 1;
                if ( message is PngPickerMessage.Ready )
                {
                    becameReady = true;
                }
            }

            return becameReady;
        }

        var processRunner = runner ?? new ProcessRunner( );
        var result = await processRunner
            .RunAsync( command.Executable, command.Arguments, Limits( ),
                ReadOnlyMemory<byte>.Empty,
                stop, Ready,
                new Dictionary<string, string?>
                {
                    [EnvironmentNames.GDKBACKEND] = "x11",
                    [EnvironmentNames.GMESSAGESDEBUG] = null,
                    [EnvironmentNames.GDEBUG] = null,
                    [EnvironmentNames.GTKDEBUG] = null,
                    [EnvironmentNames.GDKDEBUG] = null
                }, feed: feed )
            .ConfigureAwait( false );

        if ( result.Failure == ProcessFailure.Canceled )
        {
            return new( wording == CompanionKind.About ? WorkerNoticeId.AboutCanceled : WorkerNoticeId.SettingsCanceled );
        }

        var messages = result
            .Text.Split( '\n' )
            .Select( line => PngPickerProtocol.Read( line.TrimEnd( '\r' ) ) )
            .ToArray( );

        var failure = messages
            .OfType<PngPickerMessage.Failed>( )
            .FirstOrDefault( );

        if ( failure is not null )
        {
            var reason = new DiagnosticWorkerNotice( failure.Reason );

            return new( wording == CompanionKind.About ? new AboutFailedNotice( reason ) : new SettingsFailedNotice( reason ) );
        }

        if ( !result.Success || !messages.Any( message => message is PngPickerMessage.Ready ) )
        {
            var reason = ProcessNotices.Exit( result );

            return new( wording == CompanionKind.About ? new AboutIncompleteNotice( reason ) : new SettingsIncompleteNotice( reason ) );
        }

        return new( null, messages
            .OfType<PngPickerMessage.ClipboardHandoff>( )
            .LastOrDefault( )
            ?.Text );
    }

    private const int DiscoveryOutputBytes = 1024 * 1024;

    private ProcessLimits Limits( )
    {
        var lifetime = childLifetime ?? (wording == CompanionKind.Settings ? ChildLifetime.SurviveParent : ChildLifetime.Owned);

        var outputBytes = feed is null ? PngPickerProtocol.MaximumOutputBytes : DiscoveryOutputBytes;

        var closeGrace = OperatingSystem.IsWindows( ) && wording == CompanionKind.Settings && childLifetime == ChildLifetime.Owned ? 8 : 2;

        return new( Timeout.InfiniteTimeSpan, outputBytes, HoldInputOpen: true,
            StartupDeadline: startupDeadline ?? TimeSpan.FromSeconds( 10 ), InputCloseGrace: TimeSpan.FromSeconds( closeGrace ), Lifetime: lifetime );
    }
}
