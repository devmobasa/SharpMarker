using System.Text;
using System.Text.Json;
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
    [Trait( "Category", "Linux" )]
    public async Task DiagnosticsCannotBeEnabledByTheEnvironmentButExplicitPropertyWorks( )
    {
        await CiValidation.Diagnostics( Workspace.Repository, ToolProcess.Dotnet, cancellation: TestContext.Current.CancellationToken );
    }

    [Theory]
    [InlineData( "error", true )]
    [InlineData( "warning", false )]
    [Trait( "Category", "Linux" )]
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
    [Trait( "Category", "Linux" )]
    public async Task NativeCliValidatorRefusesAnExecutableWithIncorrectCliBehaviour( )
    {
        await Assert.ThrowsAsync<InvalidDataException>( ( ) =>
            CiValidation.NativeCli( Workspace.Repository, "/bin/true", TestContext.Current.CancellationToken ) );
    }

    [Theory]
    [InlineData( "Wayscriber", "1.0.0", "", false, true )]
    [InlineData( "Wayscriber", "0.1.0", "", false, false )]
    [InlineData( "Wayscriber", "1.0.01", "", false, false )]
    [InlineData( "SharpMarker", "1.0.0", "", false, false )]
    [InlineData( "Wayscriber", "2.0.0", "Wayscriber 1.0.0+", false, false )]
    [InlineData( "Wayscriber", "2.0.0", "Wayscriber 1.0.0+", true, false )]
    [Trait( "Category", "Linux" )]
    public async Task NativeCliValidatorRequiresTheProductNameAndIdentityVersion(
        string product, string version, string versionError, bool aboutOnly, bool accepted )
    {
        using var work = new Workspace( );
        var identity = PackagingFixtures.Wayscriber with { Version = "1.0.0" };
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        work.Write( PackageIdentity.DefaultPath, JsonSerializer.Serialize( identity, options ) );

        var cli = work.Write( "cli", CliStandIn( product, version, versionError, aboutOnly ) );
        FileModes.Set( cli, PackagingFixtures.Executable );

        var validation = CiValidation.NativeCli( work.Root, cli, TestContext.Current.CancellationToken );

        if ( accepted )
        {
            await validation;
        }
        else
        {
            await Assert.ThrowsAsync<InvalidDataException>( ( ) => validation );
        }
    }

    /// <summary>A command line that answers every case of the native CLI smoke test with the supplied product and version.</summary>
    private static string CliStandIn( string product, string version, string versionError, bool aboutOnly )
    {
        var versionLine = $"{product} {version}+{PackagingFixtures.Commit}";
        var plainVersion = aboutOnly ? $"Wayscriber 1.0.0+{PackagingFixtures.Commit}" : versionLine;
        var plainError = aboutOnly ? "" : versionError;

        return $$"""
            #!/bin/sh
            case "$*" in
                "") echo "Usage: --help"; exit 0 ;;
                "--help" | "--help --active" | "-h") echo "--version"; exit 0 ;;
                "--version") echo "{{plainVersion}}"; echo "{{plainError}}" >&2; exit 0 ;;
                "--about --version") echo "{{versionLine}}"; echo "{{versionError}}" >&2; exit 0 ;;
                "--print-config" | "-c ~/absent.json --print-config") echo "# Source: built-in defaults" >&2; echo '{"schemaVersion": 1}'; exit 0 ;;
                "--toggle" | "--signal") echo "Wayscriber is not running." >&2; exit 3 ;;
                "-a -- extra") echo "Nothing may follow after --" >&2; exit 2 ;;
                "--about --active") echo "--about cannot be combined" >&2; exit 2 ;;
                "--about") echo "About needs a display" >&2; exit 1 ;;
                *) echo "Unknown argument" >&2; exit 2 ;;
            esac

            """;
    }
}
