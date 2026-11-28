using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>Pastes a colour into the shipped picker and copies its preview back, both through the real wl-clipboard.</summary>
internal static class Phase7Clipboard
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.Phase7Clipboard, "Paste and copy picker colours through real wl-clipboard.",
        [ProofOptions.AppOption], [], [], Run );

    private const string TextType = "text/plain;charset=utf-8";

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( ProtocolNames.ConfigJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        string[] arguments =
            [CliOptions.Active, CliOptions.Config, config, CliOptions.Session, Path.Combine( overlay.Nested.Root, LocalNames.ClipboardWayscriber )];

        var app = await overlay
            .Launch( "app", arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        var step = 0;
        var copies = 0;

        // Every snapshot keeps its UI tree as evidence.
        async Task<List<JsonObject>> Snapshot( )
        {
            var ui = (await app
                .Snapshot( cancellation: cancellation )
                .ConfigureAwait( false )).Ui;

            overlay.Keep( ProtocolNames.Ui + (++step).ToString( CultureInfo.InvariantCulture ) + StorageNames.Json, ui );

            return [.. ui.OfType<JsonObject>( )];
        }

        async Task Click( string key )
        {
            var (x, y) = OwnedOverlay.Center( (await Snapshot( )
                .ConfigureAwait( false )).First( node => Key( node ) == key ) );

            await overlay
                .Point( $"move {x} {y}\ndown\nup", cancellation )
                .ConfigureAwait( false );
        }

        Task Copy( string text ) => overlay.ClipboardOffer( TextType, Encoding.UTF8.GetBytes( text ), confined: false,
            name: LocalNames.WlCopy + (++copies).ToString( CultureInfo.InvariantCulture ) );

        await Click( PropertyNames.ToolbarPicker )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( async ( ) => (await Snapshot( )
                .ConfigureAwait( false )).Any( node => Key( node ) == TokenNames.Picker ), app.Process, "The picker", cancellation: cancellation )
            .ConfigureAwait( false );

        await Copy( "#12ab34" )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.V, "ctrl" )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( async ( ) => (await Snapshot( )
                .ConfigureAwait( false )).Any( node => Key( node ) == ProtocolNames.PickerHex &&
                                                       Label( node )
                                                           .Equals( "#12ab34", StringComparison.OrdinalIgnoreCase ) ), app.Process, "The pasted picker colour",
            cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.PickerPastePng )
            .ConfigureAwait( false );

        await Copy( "#ff0000" )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.C, "ctrl" )
            .ConfigureAwait( false );

        await RequirePublished( overlay, Snapshot )
            .ConfigureAwait( false );

        // Change the external clipboard, proving the picker published its preview rather than observing our original write.
        await Copy( "#ff0000" )
            .ConfigureAwait( false );

        await Click( LocalNames.PickerCopy )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( async ( ) => Text( await overlay
                                         .ClipboardRead( LocalNames.Text )
                                         .ConfigureAwait( false ) ) ==
                                     LocalNames.Value12ab34, app.Process, "The picker's Copy button", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.PickerCopyPng )
            .ConfigureAwait( false );

        await app
            .Stop( HarnessSignal.Terminate, 10 )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.PickerPasteExactHex] = true,
            [LocalNames.PickerCopyReplacesExternalClipboard] = true,
            [ToolingTokens.ProtocolNames.ExitCode] = 0
        };
    }

    /// <summary>Ctrl+C in the picker must replace the clipboard with the preview colour within five seconds.</summary>
    private static async Task RequirePublished( OwnedOverlay overlay, Func<Task<List<JsonObject>>> snapshot )
    {
        var started = Stopwatch.GetTimestamp( );
        while ( true )
        {
            var copied = await overlay
                .ClipboardRead( LocalNames.Text )
                .ConfigureAwait( false );

            if ( Text( copied ) == LocalNames.Value12ab34 )
            {
                return;
            }

            if ( Stopwatch.GetElapsedTime( started ) >= TimeSpan.FromSeconds( 5 ) )
            {
                await snapshot( )
                    .ConfigureAwait( false );

                throw new ProofFailure( "Picker copy did not publish the preview color: " + (copied is null ? "no text" : Encoding.UTF8.GetString( copied )) );
            }

            await Task
                .Delay( 50 )
                .ConfigureAwait( false );
        }
    }

    private static string? Text( byte[]? content ) => content is null
        ? null
        : Encoding
            .UTF8.GetString( content )
            .ToLowerInvariant( );

    private static string? Key( JsonObject node ) => node[PropertyNames.Key]
        ?.GetValue<string>( );

    private static string Label( JsonObject node ) => node[PropertyNames.Label]
                                                          ?.GetValue<string>( ) ??
                                                      "";
}

file static class LocalNames
{
    internal const string ClipboardWayscriber = "clipboard.wayscriber";

    internal const string Phase7Clipboard = "phase7-clipboard";

    internal const string PickerCopy = "picker:copy";

    internal const string PickerCopyPng = "picker-copy.png";

    internal const string PickerCopyReplacesExternalClipboard = "picker_copy_replaces_external_clipboard";

    internal const string PickerPasteExactHex = "picker_paste_exact_hex";

    internal const string PickerPastePng = "picker-paste.png";

    internal const string Text = "text";

    internal const string Value12ab34 = "#12ab34";

    internal const string WlCopy = "wl-copy-";
}
