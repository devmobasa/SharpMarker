using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

internal sealed class InstallerFixture : IDisposable
{
    internal Workspace Work { get; } = new( );

    internal string Prefix => Path.Combine( Work.Root, "prefix" );

    internal string Launcher => Path.Combine( Prefix, "bin/wayscriber" );

    internal Dictionary<string, string> Environment { get; } = new( StringComparer.Ordinal );

    internal async Task Prepare( )
    {
        var sdk = Work.Write( "sdk/dotnet", """
                                            #!/bin/sh
                                            set -eu
                                            case "$1" in
                                                build) exit 0 ;;
                                                *.dll) exec "$REAL_DOTNET" "$@" ;;
                                                publish) ;;
                                                *) exit 23 ;;
                                            esac
                                            project=$2
                                            out=
                                            while [ "$#" -gt 0 ]; do
                                                if [ "$1" = --output ]; then
                                                    shift
                                                    out=$1
                                                fi
                                                shift
                                            done
                                            mkdir -p "$out/licenses"
                                            cp "$SM_FIXTURE_REPOSITORY"/licenses/*.txt "$out/licenses/"
                                            cp "$SM_FIXTURE_REPOSITORY/THIRD-PARTY-NOTICES.md" "$SM_FIXTURE_REPOSITORY/LICENSE" "$out/"
                                            case "$project" in
                                                *Configurator*) name=SharpMarker.Configurator; version="1.0.0+$SM_FIXTURE_COMMIT" ;;
                                                *) name=SharpMarker.App; version="Wayscriber 0.1.0+$SM_FIXTURE_COMMIT" ;;
                                            esac
                                            if [ "${SM_FIXTURE_MISSING_NOTICE:-}" = "$name/THIRD-PARTY-NOTICES.md" ]; then
                                                rm "$out/THIRD-PARTY-NOTICES.md"
                                            fi
                                            if [ "${SM_FIXTURE_MISSING_NOTICE:-}" = "$name/LICENSE" ]; then
                                                rm "$out/LICENSE"
                                            fi
                                            {
                                                printf '#!/bin/sh\n'
                                                if [ "$name" = SharpMarker.App ]; then
                                                    printf '%s\n' 'case "$0" in */bin/wayscriber)'
                                                    printf '%s\n' 'case "${SM_FIXTURE_FAILURE:-}" in'
                                                    printf '%s\n' 'signal) kill -TERM "$PPID"; exit 0 ;;'
                                                    printf '%s\n' 'wrong-version) printf "wrong-version\n"; exit 0 ;;'
                                                    printf '%s\n' 'esac ;; esac'
                                                fi
                                                printf 'printf "%%s\\n" "%s"\n' "$version"
                                            } > "$out/$name"
                                            chmod 755 "$out/$name"
                                            if [ "$name" = SharpMarker.App ]; then
                                                printf 'native-library-fixture' > "$out/libfixture.so"
                                            fi
                                            """ +
                                            "\n" );

        var noPython = Work.Write( "sdk/python3", "#!/bin/sh\nprintf 'Python must not be used by installation' >&2\nexit 99\n" );
        Assert.Equal( 0, (await ToolProcess.Run( "/bin/chmod", ["755", sdk, noPython], cancellation: TestContext.Current.CancellationToken )).ExitCode );
        var revision = await ToolProcess.Run( "git", ["rev-parse", "HEAD"], Workspace.Repository, cancellation: TestContext.Current.CancellationToken );
        Environment["PATH"] = Path.GetDirectoryName( sdk ) + ":/usr/bin:/bin";
        Environment["PREFIX"] = Prefix;
        Environment["HOME"] = Work.Root;

        // The wrapper sits first in PATH, so the real host must be an absolute path outside it or the wrapper recurses.
        Assert.True( Path.IsPathFullyQualified( ToolProcess.Dotnet ), $"Resolved .NET host is not absolute: {ToolProcess.Dotnet}" );
        Assert.False( ToolProcess.Dotnet.StartsWith( Path.GetDirectoryName( sdk )! + "/", StringComparison.Ordinal ),
            "The real .NET host must not be the fixture wrapper" );

        Environment["REAL_DOTNET"] = ToolProcess.Dotnet;
        Environment["SM_FIXTURE_COMMIT"] = revision.Output.Trim( );
        Environment["SM_FIXTURE_REPOSITORY"] = Workspace.Repository;
    }

    internal Task<CommandResult> Install( params string[] args ) => InstallFrom( Workspace.Repository, args );

    internal Task<CommandResult> InstallFrom( string directory, params string[] args ) => ToolProcess.Run(
        Path.Combine( Workspace.Repository, "install-local.sh" ), args, directory, Environment, TimeSpan.FromSeconds( 60 ),
        TestContext.Current.CancellationToken );

    public void Dispose( ) => Work.Dispose( );
}
