using System.Text;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class ValidationTests
{
    [Theory]
    [InlineData( "utf-8" )]
    [InlineData( "utf-16" )]
    [InlineData( "utf-16BE" )]
    public void DiagnosticsProbeFindsEachChannelInEveryBinaryStringEncoding( string encoding )
    {
        using var work = new Workspace( );
        var binary = work.Write( "app", "" );
        File.WriteAllBytes( binary, Encoding
            .GetEncoding( encoding )
            .GetBytes( "prefix WAYSCRIBER_OWNED_DIAGNOSTICS suffix" ) );

        Assert.True( CiValidation.ContainsChannel( binary, "WAYSCRIBER_OWNED_DIAGNOSTICS" ) );
        Assert.False( CiValidation.ContainsChannel( binary, "WAYSCRIBER_CADENCE_TRACE" ) );
    }

    [Fact]
    public async Task DiagnosticsCannotBeEnabledByTheEnvironmentButExplicitPropertyWorks( )
    {
        await CiValidation.Diagnostics( Workspace.Repository, ToolProcess.Dotnet, cancellation: TestContext.Current.CancellationToken );
    }

    [Theory]
    [InlineData( "error", true )]
    [InlineData( "warning", false )]
    public async Task ForgedPermitControlOmitsWarningsAsErrorsSoADowngradedDiagnosticIsCaught( string severity, bool accepted )
    {
        using var work = new Workspace( );
        var record = Path.Combine( work.Root, "arguments" );

        // Stand-in SDK: reports SMSTYLE001 for the probe source with the given severity, failing the build only for an error.
        var sdk = work.Write( "dotnet", $$"""
                                          #!/bin/sh
                                          printf '%s\n' "$@" > '{{record}}'
                                          for argument in "$@"; do
                                              case "$argument" in -p:CustomBeforeMicrosoftCommonTargets=*) target=${argument#*=} ;; esac
                                          done
                                          source=$(sed -n 's/.*Compile Include="\([^"]*\)".*/\1/p' "$target")
                                          printf '%s(1,1): {{severity}} SMSTYLE001: Use braces [%s]\n' "$source" "$2"
                                          [ {{severity}} = warning ]
                                          """ +
                                        "\n" );

        if ( OperatingSystem.IsLinux( ) )
        {
            File.SetUnixFileMode( sdk, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }

        var project = Path.Combine( Workspace.Repository, "src/SharpMarker.Interaction/SharpMarker.Interaction.csproj" );

        var control = ReadabilityValidation.ForgedPermit( Workspace.Repository, sdk, project, TextWriter.Null, null, TestContext.Current.CancellationToken );

        if ( accepted )
        {
            await control;
        }
        else
        {
            await Assert.ThrowsAsync<InvalidDataException>( ( ) => control );
        }

        var arguments = File.ReadAllLines( record );
        Assert.Equal( new[] { "build", project, "-c", "Release", "--no-restore", "-p:BuildProjectReferences=false", "-p:SharpMarkerGenerationPass=true" },
            arguments[..7] );

        Assert.StartsWith( "-p:SharpMarkerInternalGeneration=", arguments[7], StringComparison.Ordinal );
        Assert.StartsWith( "-p:CustomBeforeMicrosoftCommonTargets=", arguments[8], StringComparison.Ordinal );
        Assert.Equal( MsBuildNodes.Arguments, arguments[9..] );
        Assert.DoesNotContain( "-warnaserror", arguments );
    }

    [Fact]
    public async Task NativeCliValidatorRefusesAnExecutableWithIncorrectCliBehaviour( )
    {
        await Assert.ThrowsAsync<InvalidDataException>( ( ) => CiValidation.NativeCli( "/bin/true", cancellation: TestContext.Current.CancellationToken ) );
    }

    [Theory]
    [InlineData( "Wayscriber", true )]
    [InlineData( "SharpMarker", false )]
    public async Task NativeCliValidatorAcceptsOnlyAVersionLineThatNamesWayscriber( string product, bool accepted )
    {
        using var work = new Workspace( );
        var cli = work.Write( "cli", CliStandIn( product ) );
        FileModes.Set( cli, PackagingFixtures.Executable );

        var validation = CiValidation.NativeCli( cli, cancellation: TestContext.Current.CancellationToken );

        if ( accepted )
        {
            await validation;
        }
        else
        {
            await Assert.ThrowsAsync<InvalidDataException>( ( ) => validation );
        }
    }

    /// <summary>A command line that answers every case of the native CLI smoke test, reporting <paramref name="product"/> as its name.</summary>
    private static string CliStandIn( string product )
    {
        var version = product + " 0.1.0+" + PackagingFixtures.Commit;

        return $$"""
            #!/bin/sh
            case "$*" in
                "") echo "Usage: --help"; exit 0 ;;
                "--help" | "--help --active" | "-h") echo "--version"; exit 0 ;;
                "--version" | "--about --version") echo "{{version}}"; exit 0 ;;
                "--print-config" | "-c ~/absent.json --print-config") echo "# Source: built-in defaults" >&2; echo '{"schemaVersion": 1}'; exit 0 ;;
                "--toggle" | "--signal") echo "Wayscriber is not running." >&2; exit 1 ;;
                "-a -- extra") echo "Nothing may follow after --" >&2; exit 1 ;;
                "--about --active") echo "--about cannot be combined" >&2; exit 1 ;;
                "--about") echo "About needs a display" >&2; exit 1 ;;
                *) echo "Unknown argument" >&2; exit 1 ;;
            esac

            """;
    }
}
