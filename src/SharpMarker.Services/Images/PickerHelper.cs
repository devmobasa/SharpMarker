using SharpMarker.Config;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Processes;

namespace SharpMarker.Services.Images;

public sealed record HelperCommand( string Executable, IReadOnlyList<string> Arguments );

/// <summary>Bounded JSON-lines helper with a parent-owned stdin liveness pipe.</summary>
public sealed class PickerHelper( IProcessRunner? runner = null )
{
    public async Task<FileChooserOutcome> PickAsync( HelperCommand command, CancellationToken stop )
    {
        using var observed = new MemoryStream( );
        var checkedBytes = 0;

        bool Ready( ReadOnlyMemory<byte> bytes )
        {
            observed.Write( bytes.Span );
            var buffer = observed.GetBuffer( );
            for ( var index = checkedBytes; index < observed.Length; index++ )
            {
                if ( buffer[index] != '\n' )
                {
                    continue;
                }

                var line = System.Text.Encoding.UTF8.GetString( buffer, checkedBytes, index - checkedBytes );
                checkedBytes = index + 1;
                if ( PngPickerProtocol.Read( line ) is PngPickerMessage.Ready )
                {
                    return true;
                }
            }

            return false;
        }

        var result = await (runner ?? new ProcessRunner( ))
            .RunAsync( command.Executable, command.Arguments,
                new( Timeout.InfiniteTimeSpan, PngPickerProtocol.MaximumOutputBytes, HoldInputOpen: true,
                    StartupDeadline: TimeSpan.FromSeconds( 10 ), Lifetime: ChildLifetime.Owned ),
                input: ReadOnlyMemory<byte>.Empty, cancellationToken: stop, ready: Ready,
                environment: new Dictionary<string, string?>
                {
                    [EnvironmentNames.GDKBACKEND] = "x11",
                    [EnvironmentNames.GMESSAGESDEBUG] = null,
                    [EnvironmentNames.GDEBUG] = null,
                    [EnvironmentNames.GTKDEBUG] = null,
                    [EnvironmentNames.GDKDEBUG] = null
                } )
            .ConfigureAwait( false );

        if ( result.Failure == ProcessFailure.Canceled )
        {
            return new FileChooserOutcome.Cancelled( );
        }

        if ( result.Failure is not null )
        {
            return new FileChooserOutcome.Failed( new FallbackChooserFailedNotice( ProcessNotices.Failure( result.Failure.Value ) ) );
        }

        var ready = false;
        foreach ( var line in result.Text.Split( '\n' ) )
        {
            var message = PngPickerProtocol.Read( line.TrimEnd( '\r' ) );
            if ( message is PngPickerMessage.Ready )
            {
                ready = true;
            }
            else if ( ready && result.ExitCode == 0 && message is PngPickerMessage.Selected selected && Path.IsPathFullyQualified( selected.Path ) )
            {
                return new FileChooserOutcome.Selected( selected.Path );
            }
            else if ( ready && message is PngPickerMessage.Cancelled )
            {
                return new FileChooserOutcome.Cancelled( );
            }
            else if ( message is PngPickerMessage.Failed failed )
            {
                return new FileChooserOutcome.Failed( new DiagnosticWorkerNotice( failed.Reason ) );
            }
        }

        return new FileChooserOutcome.Failed( WorkerNoticeId.FallbackChooserInvalid );
    }
}
