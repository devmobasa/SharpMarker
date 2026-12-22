using System.Net.Sockets;
using SharpMarker.Config;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
[Trait( "Category", "Linux" )]
public sealed class IntegrationServiceWaitTests
{
    [Theory]
    [InlineData( "relative" )]
    [InlineData( "absolute" )]
    [InlineData( "missing" )]
    public async Task PreparedServiceWaitsForItsOwnWaylandSocketAndBoundsMissingSocketRetries( string kind )
    {
        var root = Directory.CreateTempSubdirectory( "sm-unit-wait-" );
        using var sleep = new StandInTool( "echo wait >> \"$0.calls\"\n", "sleep" );
        using var socket = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        try
        {
            var path = Path.Combine( root.FullName, "wayland-test" );
            if ( kind != "missing" )
            {
                socket.Bind( new UnixDomainSocketEndPoint( path ) );
            }

            var unit = IntegrationFiles.Service( "/opt/wayscriber" );
            const string prefix = "ExecStartPre=/bin/sh -c '";
            var directive = unit
                .Split( '\n' )
                .Single( line => line.StartsWith( prefix, StringComparison.Ordinal ) );

            // systemd removes outer quoting and turns $$ into a literal dollar before passing the shell's argument.
            var command = directive[prefix.Length..^1]
                .Replace( "$$", "$", StringComparison.Ordinal );

            var result = await new ProcessRunner( ).RunAsync( "/bin/sh", ["-c", command], new( TimeSpan.FromSeconds( 5 ) ),
                cancellationToken: TestContext.Current.CancellationToken,
                environment: new Dictionary<string, string?>
                {
                    ["PATH"] = sleep.Folder + ":/usr/bin:/bin",
                    ["XDG_RUNTIME_DIR"] = root.FullName,
                    ["WAYLAND_DISPLAY"] = kind == "absolute" ? path : "wayland-test"
                } );

            Assert.Null( result.Failure );
            Assert.Equal( kind == "missing" ? 1 : 0, result.ExitCode );
            Assert.Equal( kind == "missing" ? 10 : 0, File.Exists( sleep.Path + ".calls" )
                ? File.ReadAllLines( sleep.Path + ".calls" )
                    .Length
                : 0 );

            Assert.Contains( "RestartPreventExitStatus=4 75\nSuccessExitStatus=75\n", unit );
            Assert.Contains( "RestartSec=5\n", unit );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
