using System.Diagnostics;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Spikes;

/// <summary>Commands remain blocked until a roundtrip acknowledgement, or fail if the private keyboard exits.</summary>
internal sealed class HoldKeyboardDriver( OwnedOverlay overlay, Process process, CancellationToken cancellation )
{
    private int _sequence;

    public static async Task<HoldKeyboardDriver> Start( OwnedOverlay overlay, CancellationToken cancellation )
    {
        var socket = overlay.Private( EnvironmentNames.XDGRUNTIMEDIR, overlay.Environment[ToolingTokens.EnvironmentNames.WAYLANDDISPLAY] );
        var process = overlay.Spawn( [overlay.Options.Dotnet, typeof( Program ).Assembly.Location, LocalNames.P0Keyboard, socket], LocalNames.StepKeyboard,
            input: true );

        await OwnedOverlay
            .Wait( ( ) => overlay
                .Trace( LocalNames.StepKeyboard )
                .Split( '\n' )
                .Contains( "ready" ), process, "Fixed-keymap keyboard ready", cancellation: cancellation )
            .ConfigureAwait( false );

        return new HoldKeyboardDriver( overlay, process, cancellation );
    }

    public Task Send( string command ) => Send( command, cancellation );

    public async Task Send( string command, CancellationToken stop )
    {
        var id = (++_sequence).ToString( System.Globalization.CultureInfo.InvariantCulture );
        Proof.Require( !process.HasExited, "The keyboard exited before " + command );
        await process
            .StandardInput.WriteLineAsync( (command + " " + id).AsMemory( ), stop )
            .ConfigureAwait( false );

        await process
            .StandardInput.FlushAsync( stop )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => overlay
                .Trace( LocalNames.StepKeyboard )
                .Split( '\n' )
                .Contains( "ack " + id ), null, "Keyboard acknowledgement " + id, cancellation: stop )
            .ConfigureAwait( false );
    }

    public Task Finish( ) => Finish( cancellation );

    public async Task Finish( CancellationToken stop )
    {
        await Send( LocalNames.Quit, stop )
            .ConfigureAwait( false );

        await process
            .WaitForExitAsync( stop )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), stop )
            .ConfigureAwait( false );

        Proof.Require( process.ExitCode == 0, "The acknowledged keyboard failed on exit." );
    }
}

file static class LocalNames
{
    internal const string P0Keyboard = "--p0-keyboard";

    internal const string Quit = "quit";

    internal const string StepKeyboard = "step-keyboard";
}
