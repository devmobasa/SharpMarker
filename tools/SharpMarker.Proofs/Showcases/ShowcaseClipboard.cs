using SharpMarker.Tooling;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Showcases;

/// <summary>File-backed clipboard tools; neither script connects to a compositor or clipboard service.</summary>
internal static class ShowcaseClipboard
{
    private const string Bin = "fake-clipboard-bin";

    internal const string TextFile = "fake-clipboard.txt";

    internal static Dictionary<string, string>? Environment( OwnedOverlay overlay, string name )
    {
        if ( name is not (ProtocolNames.CaptureReview or ProtocolNames.MarkdownLists) )
        {
            return null;
        }

        if ( !OperatingSystem.IsLinux( ) )
        {
            throw new PlatformNotSupportedException( "Showcases use Linux owned compositors." );
        }

        var folder = Directory.CreateDirectory( overlay.Private( "TMPDIR", Bin ) ).FullName;
        var file = name == ProtocolNames.CaptureReview ? "fake-clipboard.png" : TextFile;
        WriteTool( folder, PathNames.WlCopy, "#!/bin/sh\nset -eu\ncat > \"$TMPDIR/" + file + "\"\n" );
        if ( name == ProtocolNames.MarkdownLists )
        {
            WriteTool( folder, "wl-paste", """
                #!/bin/sh
                set -eu
                if [ "$1" = --list-types ]; then
                    printf '%s\n' 'text/plain;charset=utf-8'
                else
                    cat "$TMPDIR/fake-clipboard.txt"
                fi

                """ );
        }

        return new( StringComparer.Ordinal ) { [ToolingTokens.PropertyNames.PATH] = folder + ":" + overlay.Environment[ToolingTokens.PropertyNames.PATH] };
    }

    private static void WriteTool( string folder, string name, string script )
    {
        if ( !OperatingSystem.IsLinux( ) )
        {
            throw new PlatformNotSupportedException( "Clipboard fakes require executable shell scripts." );
        }

        var path = Path.Combine( folder, name );
        File.WriteAllText( path, script );
        File.SetUnixFileMode( path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
    }
}
