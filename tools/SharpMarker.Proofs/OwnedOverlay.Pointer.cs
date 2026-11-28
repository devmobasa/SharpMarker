using System.Diagnostics;
using System.Globalization;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs;

/// <summary>One-shot pointer helpers, for steps whose presses must never outlive them.</summary>
internal sealed partial class OwnedOverlay
{
    /// <summary>The end of every one-shot pointer script: every button released, whatever the script pressed.</summary>
    internal const string Release = "\nup\nup middle\nup right\n";

    private int _gestures;

    private Process? _desktopPointer;

    private (int Width, int Height) _desktopExtent;

    /// <summary>
    /// Runs a pointer script in a helper of its own that releases every button at the end, so no press outlives its step even when
    /// the script fails. The step fails when the helper rejects a command or exits with an error. Scripts use the output's size
    /// unless they give the size of the space their coordinates are in. A desktop pointer is bound to no output, so its coordinates
    /// span the whole layout.
    /// </summary>
    public async Task Gesture( string script, int? width = null, int? height = null, CancellationToken cancellation = default, bool desktop = false )
    {
        if ( Options.Compositor == Compositors.ContainerCompositor.Kwin )
        {
            await Point( script + Release, cancellation ).ConfigureAwait( false );

            return;
        }

        if ( Options.Compositor == Compositors.ContainerCompositor.Sway && desktop )
        {
            await DesktopPoint( script, width ?? Width, height ?? Height, cancellation ).ConfigureAwait( false );

            return;
        }

        var name = LocalNames.Pointer +
                   Interlocked
                       .Increment( ref _gestures )
                       .ToString( CultureInfo.InvariantCulture );

        var helper = Spawn( [
            Path.Combine( Output, ToolingTokens.PathNames.Input, ToolingTokens.PathNames.Vptr ), (width ?? Width).ToString( CultureInfo.InvariantCulture ),
            (height ?? Height).ToString( CultureInfo.InvariantCulture ), .. (desktop ? Array.Empty<string>( ) : [TestOutput])
        ], name, input: true );

        try
        {
            await RunOnce( helper, Path.Combine( Output, name + ToolingTokens.PathNames.Trace ), script, cancellation )
                .ConfigureAwait( false );
        }
        finally
        {
            Finish( helper );
        }

        await Task
            .Delay( 150, cancellation )
            .ConfigureAwait( false );
    }

    private async Task DesktopPoint( string script, int width, int height, CancellationToken cancellation )
    {
        if ( _desktopPointer is not null && _desktopExtent != (width, height) )
        {
            Nested.Stop( _desktopPointer );
            _desktopPointer = null;
        }

        _desktopExtent = (width, height);
        _desktopPointer ??= Spawn( [Path.Combine( Output, ToolingTokens.PathNames.Input, ToolingTokens.PathNames.Vptr ),
            width.ToString( CultureInfo.InvariantCulture ), height.ToString( CultureInfo.InvariantCulture )], "desktop-pointer", input: true );

        try
        {
            await SendPointer( _desktopPointer, Path.Combine( Output, "desktop-pointer.trace" ), script, cancellation ).ConfigureAwait( false );
        }
        finally
        {
            await SendPointer( _desktopPointer, Path.Combine( Output, "desktop-pointer.trace" ), Release, CancellationToken.None ).ConfigureAwait( false );
        }
    }

    /// <summary>
    /// Ends a one-shot helper: end of input lets it release its buttons and exit, and SIGTERM does the same if it is still running.
    /// A helper that exited before reading leaves a broken pipe, which is closed here so disposal reports the step's own failure.
    /// </summary>
    private void Finish( Process helper )
    {
        try
        {
            helper.StandardInput.Close( );
        }
        catch ( IOException )
        {
            // The helper exited before reading its script; its exit code and trace say why.
        }

        if ( !helper.HasExited )
        {
            Nested.Stop( helper );
        }
    }

    /// <summary>
    /// Sends a script and the release to a one-shot pointer helper and lets it finish. A rejected command fails the step even when
    /// the helper still exits cleanly.
    /// </summary>
    internal static async Task RunOnce( Process helper, string trace, string script, CancellationToken cancellation = default )
    {
        await helper
            .StandardInput.WriteAsync( (script + Release).AsMemory( ), cancellation )
            .ConfigureAwait( false );

        helper.StandardInput.Close( );
        await helper
            .WaitForExitAsync( cancellation )
            .WaitAsync( TimeSpan.FromSeconds( 8 ), cancellation )
            .ConfigureAwait( false );

        var log = File.Exists( trace )
            ? File
                .ReadAllText( trace )
                .Trim( )
            : "";

        Proof.Require( !log.Contains( "bad command:", StringComparison.Ordinal ), "The pointer helper rejected a command: " + log );
        Proof.Require( helper.ExitCode == 0, $"Pointer injection failed with exit code {helper.ExitCode}: {log}" );
    }
}

file static class LocalNames
{
    internal const string Pointer = "pointer-";
}
