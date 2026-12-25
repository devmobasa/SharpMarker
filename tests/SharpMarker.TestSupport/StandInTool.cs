using System.Diagnostics;
using SharpMarker.Foundation;

namespace SharpMarker.TestSupport;

/// <summary>An executable shell script that stands in for a helper such as wl-copy; deleted on disposal.</summary>
/// <remarks>
/// The executable file is written by a child process (<c>install</c>), never by this process. Tests start processes
/// in parallel, and a child that another test is starting holds a copy of every descriptor this process has open until
/// it reaches <c>execve</c>. If this process had written the script, such a copy of its write descriptor could outlive
/// the write, and starting the script then fails with ETXTBSY ("Text file busy").
/// </remarks>
[System.Runtime.Versioning.SupportedOSPlatform( OsPlatformNames.Linux )]
internal sealed class StandInTool : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory( "wayscriber-tool-" );

    /// <param name="body">The script after its <c>#!/bin/sh</c> line.</param>
    /// <param name="name">The executable's file name, for a caller that finds the tool by name in <see cref="Folder"/>.</param>
    public StandInTool( string body, string name = "tool" )
    {
        Path = System.IO.Path.Combine( _directory.FullName, name );

        // Only the source is written here; it is never executed, so a leaked descriptor to it is harmless.
        var source = System.IO.Path.Combine( _directory.FullName, "tool.source" );
        File.WriteAllText( source, "#!/bin/sh\n" + body );
        Install( source, Path );
        File.Delete( source );
    }

    public string Path { get; }

    /// <summary>The private folder that holds only this tool and the files it writes beside itself.</summary>
    public string Folder => _directory.FullName;

    /// <summary>
    /// The complete lines a script that appends to <c>$0.calls</c> has written. The shell creates the file before the script writes its line,
    /// so a caller waiting for a call waits for a line, never for the file alone.
    /// </summary>
    public string[] Calls( )
    {
        var calls = Path + ".calls";
        if ( !File.Exists( calls ) )
        {
            return [];
        }

        var text = File.ReadAllText( calls );
        var end = text.LastIndexOf( '\n' );

        return end < 0 ? [] : text[..end].Split( '\n' );
    }

    /// <summary>Whether the script has begun a call, complete or not: a test that a tool was never called asks this, not <see cref="Calls"/>.</summary>
    public bool Called( ) => File.Exists( Path + ".calls" );

    public void Dispose( ) => _directory.Delete( true );

    private static void Install( string source, string destination )
    {
        using var install =
            Process.Start( new ProcessStartInfo( "install", ["-m", "700", "--", source, destination] )
            {
                UseShellExecute = false,
                RedirectStandardError = true,
            } ) ??
            throw new InvalidOperationException( "install did not start." );

        // Process.Dispose leaves an accessed redirected stream open, and the descriptor tests count this process's pipes.
        string error;
        using ( var errors = install.StandardError )
        {
            error = errors.ReadToEnd( );
        }

        install.WaitForExit( );
        if ( install.ExitCode != 0 )
        {
            throw new InvalidOperationException( $"install exited with {install.ExitCode}: {error}" );
        }
    }
}
