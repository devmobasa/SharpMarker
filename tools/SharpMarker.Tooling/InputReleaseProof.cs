using System.Collections;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using SharpMarker.Config;

namespace SharpMarker.Tooling;

public static class InputReleaseProof
{
    public static async Task<JsonObject> Run( string root, string output, string? aquamarine, CancellationToken cancellation = default )
    {
        Directory.CreateDirectory( output );
        var pointer = await HelperBuilder
            .Build( root, Path.Combine( output, PathNames.Input ), HelperKind.Pointer, cancellation )
            .ConfigureAwait( false );

        var inherited = Environment
            .GetEnvironmentVariables( )
            .Cast<DictionaryEntry>( )
            .ToDictionary( entry => ( string ) entry.Key, entry => ( string ) entry.Value!, StringComparer.Ordinal );

        var receipts = new JsonArray( );
        using ( var nested = new NestedCompositor( output, inherited, 800, 600, aquamarine: aquamarine ) )
        {
            await nested
                .Start( cancellation: cancellation )
                .ConfigureAwait( false );

            foreach ( var (name, signal) in new[] { ("eof", 0), ("sigterm", 15), ("sigint", 2), ("sighup", 1) } )
            {
                var child = nested.Spawn( [pointer, LocalNames.Value800, LocalNames.Value600, WidgetCommands.TEST], name,
                    new Dictionary<string, string> { [EnvironmentNames.WAYLANDDEBUG] = "client" }, input: true );

                await child
                    .StandardInput.WriteLineAsync( "mods ctrl-alt\ndown\ndown middle\ndown right\nbarrier held".AsMemory( ), cancellation )
                    .ConfigureAwait( false );

                await child
                    .StandardInput.FlushAsync( cancellation )
                    .ConfigureAwait( false );

                var trace = Path.Combine( output, name + PathNames.Trace );
                await HarnessWait
                    .Until( ( ) => File.Exists( trace ) &&
                                   File
                                       .ReadAllText( trace )
                                       .Contains( "held ", StringComparison.Ordinal ), child, "Held input proof", cancellation: cancellation )
                    .ConfigureAwait( false );

                if ( signal == 0 )
                {
                    child.StandardInput.Close( );
                }
                else
                {
                    using var identity = ProcessSignal.Open( child.Id );
                    ProcessSignal.Signal( identity, signal );
                }

                await child
                    .WaitForExitAsync( cancellation )
                    .WaitAsync( TimeSpan.FromSeconds( 5 ), cancellation )
                    .ConfigureAwait( false );

                var data = await File
                    .ReadAllTextAsync( trace, cancellation )
                    .ConfigureAwait( false );

                var modifiers = Regex.Matches( data, LocalNames.ZwpVirtualKeyboardV1DModifiers );
                var buttons = Regex.Matches( data, LocalNames.ZwlrVirtualPointerV1DButtonSDSD );
                if ( child.ExitCode != 0 ||
                     modifiers.Count < 2 ||
                     modifiers[0]
                         .Groups[1]
                         .Value.Split( ',' )[0]
                         .Trim( ) ==
                     LocalNames.Value0 ||
                     modifiers[^1]
                         .Groups[1]
                         .Value.Replace( " ", "", StringComparison.Ordinal ) !=
                     LocalNames.Value0000 ||
                     new[] { "272", "273", "274" }.Any( button => !buttons
                         .Where( match => match.Groups[1].Value == button )
                         .Select( match => match.Groups[2].Value )
                         .SequenceEqual( ["1", "0"] ) ) )
                {
                    throw new InvalidDataException( "Held input release was not proven: " + name + "; see " + trace );
                }

                receipts.Add(
                    new JsonObject { [CommandNames.Exit] = name, [LocalNames.ExplicitModifierRelease] = true, [LocalNames.AllButtonsReleased] = true } );
            }
        }

        var receipt = new JsonObject
        {
            [ProtocolNames.OwnedCompositor] = true,
            [ProtocolNames.PhysicalDesktop] = false,
            [LocalNames.HelperSha256] = Convert.ToHexStringLower( SHA256.HashData( await File
                .ReadAllBytesAsync( pointer, cancellation )
                .ConfigureAwait( false ) ) ),
            [PropertyNames.Runs] = receipts
        };

        await File
            .WriteAllTextAsync( Path.Combine( output, PathNames.ResultJson ), receipt.ToJsonString( new JsonSerializerOptions { WriteIndented = true } ) + "\n",
                cancellation )
            .ConfigureAwait( false );

        return receipt;
    }
}

file static class LocalNames
{
    internal const string AllButtonsReleased = "all_buttons_released";

    internal const string ExplicitModifierRelease = "explicit_modifier_release";

    internal const string HelperSha256 = "helper_sha256";

    internal const string Value0 = "0";

    internal const string Value0000 = "0,0,0,0";

    internal const string Value600 = "600";

    internal const string Value800 = "800";

    internal const string ZwlrVirtualPointerV1DButtonSDSD = "zwlr_virtual_pointer_v1[#@]\\d+\\.button\\([^,]+,\\s*(\\d+),\\s*(\\d+)\\)";

    internal const string ZwpVirtualKeyboardV1DModifiers = "zwp_virtual_keyboard_v1[#@]\\d+\\.modifiers\\(([^)]*)\\)";
}
