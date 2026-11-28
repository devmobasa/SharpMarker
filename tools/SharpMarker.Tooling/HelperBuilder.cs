namespace SharpMarker.Tooling;

public enum HelperKind
{
    All,
    Pointer,
    Ime
}

public static class HelperBuilder
{
    public static IReadOnlyList<HelperKind> Select( string? name )
    {
        name ??= CliCommands.Name( HelperKind.All );
        foreach ( var kind in Enum.GetValues<HelperKind>( ) )
        {
            if ( CliCommands.Name( kind ) == name )
            {
                return kind == HelperKind.All ? [HelperKind.Pointer, HelperKind.Ime] : [kind];
            }
        }

        throw new ArgumentException( "Unknown helper kind: " + name, nameof( name ) );
    }

    public static async Task<string> Build( string root, string output, HelperKind kind, CancellationToken cancellation = default )
    {
        if ( kind is not (HelperKind.Pointer or HelperKind.Ime) )
        {
            throw new ArgumentException( "Helper must be pointer or ime.", nameof( kind ) );
        }

        root = Path.GetFullPath( root );
        output = Path.GetFullPath( output );
        Directory.CreateDirectory( output );
        var pointer = kind == HelperKind.Pointer;
        var source = Path.Combine( root, pointer ? PathNames.ToolsVptrC : LocalNames.ToolsImeClientC );
        var protocols = pointer
            ? new[] { (LocalNames.ToolsProtocolsWlrVirtualPointerUnstableV1Xml, "vp"), (LocalNames.ToolsProtocolsVirtualKeyboardUnstableV1Xml, "vk") }
            : [(LocalNames.ToolsProtocolsInputMethodUnstableV2Xml, "ime")];

        foreach ( var (relative, name) in protocols )
        {
            var xml = Path.Combine( root, relative );
            await Checked( PathNames.WaylandScanner, [ProtocolNames.ClientHeader, xml, Path.Combine( output, name + LocalNames.H )], cancellation )
                .ConfigureAwait( false );

            await Checked( PathNames.WaylandScanner, [ProtocolNames.PrivateCode, xml, Path.Combine( output, name + PathNames.C )], cancellation )
                .ConfigureAwait( false );
        }

        var binary = Path.Combine( output, pointer ? PathNames.Vptr : LocalNames.ImeClient );
        var flags = new List<string> { CliOptions.O2 };
        if ( !pointer )
        {
            flags.AddRange( [CliOptions.Wall, CliOptions.Wextra, CliOptions.Werror] );
        }

        flags.AddRange( [CliOptions.I + output, CliOptions.O, binary, source] );
        flags.AddRange( protocols.Select( protocol => Path.Combine( output, protocol.Item2 + PathNames.C ) ) );
        flags.Add( CliOptions.LwaylandClient );
        if ( pointer )
        {
            flags.Add( LocalNames.Lxkbcommon );
        }

        await Checked( PathNames.Gcc, flags, cancellation )
            .ConfigureAwait( false );

        return binary;
    }

    private static async Task Checked( string executable, IEnumerable<string> arguments, CancellationToken cancellation )
    {
        var result = await ToolProcess
            .Run( executable, arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        if ( result.ExitCode != 0 )
        {
            throw new IOException( $"{executable} failed ({result.ExitCode}): {result.Error}" );
        }
    }
}

file static class LocalNames
{
    internal const string H = ".h";

    internal const string ImeClient = "ime-client";

    internal const string Lxkbcommon = "-lxkbcommon";

    internal const string ToolsImeClientC = "tools/ime-client.c";

    internal const string ToolsProtocolsInputMethodUnstableV2Xml = "tools/protocols/input-method-unstable-v2.xml";

    internal const string ToolsProtocolsVirtualKeyboardUnstableV1Xml = "tools/protocols/virtual-keyboard-unstable-v1.xml";

    internal const string ToolsProtocolsWlrVirtualPointerUnstableV1Xml = "tools/protocols/wlr-virtual-pointer-unstable-v1.xml";
}
