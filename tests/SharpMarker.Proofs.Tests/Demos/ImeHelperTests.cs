using System.Diagnostics;
using SharpMarker.Tooling;

namespace SharpMarker.Proofs.Tests;

/// <summary>
/// The input-method helper the IME proofs spawn runs only for an owned probe: it accepts the ownership variable the proofs pass and
/// refuses to start without it.
/// </summary>
[Trait( "Category", "Linux" )]
public sealed class ImeHelperTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-proof-ime-" ).FullName;

    public void Dispose( ) => Directory.Delete( _root, recursive: true );

    [Fact]
    public async Task TheHelperAcceptsTheOwnershipVariableTheProofsPassAndRefusesWithoutIt( )
    {
        var helper = await HelperBuilder.Build( Repository( ), Path.Combine( _root, "ime" ), HelperKind.Ime, TestContext.Current.CancellationToken );

        var owned = await Run( helper, owned: true );
        var unowned = await Run( helper, owned: false );

        // Owned, it gets past the check and stops only because the display it is given does not exist.
        Assert.DoesNotContain( RefusalText, owned.Error, StringComparison.Ordinal );
        Assert.Equal( NoDisplayExit, owned.ExitCode );
        Assert.Contains( RefusalText, unowned.Error, StringComparison.Ordinal );
        Assert.Equal( RefusalExit, unowned.ExitCode );
    }

    private async Task<(int ExitCode, string Error)> Run( string helper, bool owned )
    {
        var start = new ProcessStartInfo( helper )
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };

        start.Environment.Remove( EnvironmentNames.WAYSCRIBEROWNEDPROBE );
        start.Environment.Remove( WaylandSocket );
        start.Environment[WaylandDisplay] = Path.Combine( _root, "no-display" );
        if ( owned )
        {
            start.Environment[EnvironmentNames.WAYSCRIBEROWNEDPROBE] = "1";
        }

        using var process = Process.Start( start );
        if ( process is null )
        {
            throw new InvalidOperationException( $"{helper} did not start." );
        }

        var error = process.StandardError.ReadToEndAsync( TestContext.Current.CancellationToken );
        await process.WaitForExitAsync( TestContext.Current.CancellationToken );

        return (process.ExitCode, await error);
    }

    private static string Repository( )
    {
        var directory = new DirectoryInfo( AppContext.BaseDirectory );
        while ( directory is not null && !File.Exists( Path.Combine( directory.FullName, "SharpMarker.slnx" ) ) )
        {
            directory = directory.Parent;
        }

        if ( directory is null )
        {
            throw new DirectoryNotFoundException( "Cannot locate the source checkout." );
        }

        return directory.FullName;
    }

    private const string RefusalText = "owned probe only";

    private const int RefusalExit = 2;

    private const int NoDisplayExit = 1;

    private const string WaylandDisplay = "WAYLAND_DISPLAY";

    private const string WaylandSocket = "WAYLAND_SOCKET";
}
