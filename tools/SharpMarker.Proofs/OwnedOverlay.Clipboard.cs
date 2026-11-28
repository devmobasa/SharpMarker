using System.Globalization;
using SharpMarker.Tooling;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs;

/// <summary>The owned clipboard, through the real wl-copy and wl-paste in the compositor's private environment.</summary>
internal sealed partial class OwnedOverlay
{
    private int _clipboards;

    /// <summary>
    /// Offers bytes on the owned clipboard with the real wl-copy. It returns once the offer stands; the copy it forks keeps serving the
    /// bytes until another copy replaces them or the compositor stops. Its output goes to <c>name.trace</c>; a confined copy runs in
    /// the same sandbox as the application.
    /// </summary>
    public async Task ClipboardOffer( string mime, byte[] payload, bool confined = true, string? name = null, CancellationToken cancellation = default )
    {
        name ??= LocalNames.Clipboard +
                 Interlocked
                     .Increment( ref _clipboards )
                     .ToString( CultureInfo.InvariantCulture );

        var copy = Nested.Spawn( [LocalNames.WlCopy, LocalNames.Type, mime], name, input: true, confined: confined );
        await copy
            .StandardInput.BaseStream.WriteAsync( payload, cancellation )
            .ConfigureAwait( false );

        copy.StandardInput.Close( );
        await copy
            .WaitForExitAsync( cancellation )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), cancellation )
            .ConfigureAwait( false );

        Proof.Require( copy.ExitCode == 0, $"wl-copy exited with {copy.ExitCode}; see {name}.trace" );
    }

    /// <summary>The MIME types the owned clipboard offers now, or none while nothing is copied.</summary>
    public async Task<IReadOnlyList<string>> ClipboardTypes( )
    {
        var result = await ToolProcess
            .Run( LocalNames.WlPaste, [LocalNames.ListTypes], Nested.Root, Environment, TimeSpan.FromSeconds( 5 ) )
            .ConfigureAwait( false );

        return result.ExitCode == 0 ? result.Output.Split( '\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries ) : [];
    }

    /// <summary>Reads one MIME type byte for byte, so binary content such as PNG survives, or null when none of that type is offered.</summary>
    public async Task<byte[]?> ClipboardRead( string mime )
    {
        var path = Private( "TMPDIR", LocalNames.Paste +
                                      Interlocked
                                          .Increment( ref _clipboards )
                                          .ToString( CultureInfo.InvariantCulture ) );

        var result = await ToolProcess
            .Run( ToolingTokens.PathNames.BinSh, [CliOptions.C, "exec wl-paste --no-newline --type \"$1\" >\"$2\"", LocalNames.WlPaste, mime, path],
                Nested.Root, Environment, TimeSpan.FromSeconds( 5 ) )
            .ConfigureAwait( false );

        return result.ExitCode == 0
            ? await File
                .ReadAllBytesAsync( path )
                .ConfigureAwait( false )
            : null;
    }

    /// <summary>The text on the owned clipboard, or null when it holds none.</summary>
    public async Task<string?> ClipboardText( )
    {
        var result = await ToolProcess
            .Run( LocalNames.WlPaste, [LocalNames.NoNewline], Nested.Root, Environment, TimeSpan.FromSeconds( 5 ) )
            .ConfigureAwait( false );

        return result.ExitCode == 0 ? result.Output : null;
    }
}

file static class LocalNames
{
    internal const string Clipboard = "clipboard-";

    internal const string ListTypes = "--list-types";

    internal const string NoNewline = "--no-newline";

    internal const string Paste = "paste-";

    internal const string Type = "--type";

    internal const string WlCopy = "wl-copy";

    internal const string WlPaste = "wl-paste";
}
