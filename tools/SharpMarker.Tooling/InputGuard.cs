using System.Text.RegularExpressions;

namespace SharpMarker.Tooling;

public sealed class BaselineAborted( string message ) : InvalidOperationException( message );

/// <summary>Read current mapping and keyboard ownership immediately before each individual input command.</summary>
public sealed class InputGuard( Func<OverlayReadiness> readiness, Func<string, CancellationToken, Task> writer )
{
    public async Task Send( string script, CancellationToken cancellation = default )
    {
        foreach ( var line in script
                     .Split( '\n', StringSplitOptions.RemoveEmptyEntries )
                     .Select( line => line.Trim( ) )
                     .Where( line => line.Length > 0 ) )
        {
            cancellation.ThrowIfCancellationRequested( );
            var command = Regex.Replace( line, LocalNames.AckD, "" );
            var release = command == LocalNames.ModsNone || Regex.IsMatch( command, LocalNames.UpLeftMiddleRight );
            var barrier = command.StartsWith( "barrier ", StringComparison.Ordinal ) || command.StartsWith( "sleep ", StringComparison.Ordinal );
            if ( !release && !barrier && readiness( ) is not { Mapped: true, KeyboardOwned: true } )
            {
                throw new BaselineAborted( "Overlay is not mapped with keyboard ownership; no input was sent." );
            }

            await writer( line, cancellation )
                .ConfigureAwait( false );
        }
    }
}

file static class LocalNames
{
    internal const string AckD = "^ack \\d+ ";

    internal const string ModsNone = "mods none";

    internal const string UpLeftMiddleRight = "^up(?: (?:left|middle|right))?$";
}
