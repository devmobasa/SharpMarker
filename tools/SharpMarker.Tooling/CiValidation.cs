using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Tooling;

public static class CiValidation
{
    public static IReadOnlyList<string> Markers { get; } =
        [EnvironmentNames.WAYSCRIBEROWNEDDIAGNOSTICS, EnvironmentNames.WAYSCRIBERCADENCETRACE, "[seed] restored=", "[view-frame "];

    public static bool ContainsChannel( string binary, string marker )
    {
        var bytes = File.ReadAllBytes( binary );

        return new[] { Encoding.UTF8, Encoding.Unicode, Encoding.BigEndianUnicode }.Any( encoding => bytes
                                                                                                         .AsSpan( )
                                                                                                         .IndexOf( encoding.GetBytes( marker ) ) >=
                                                                                                     0 );
    }

    public static async Task Diagnostics( string root, string dotnet, string? ordinary = null, string? diagnostics = null,
        CancellationToken cancellation = default )
    {
        var environment = Environment
            .GetEnvironmentVariables( )
            .Cast<System.Collections.DictionaryEntry>( )
            .ToDictionary( entry => ( string ) entry.Key, entry => ( string ) entry.Value!, StringComparer.Ordinal );

        environment[LocalNames.SharpMarkerDiagnostics] = "true";
        foreach ( var project in new[] { ProtocolNames.SharpMarkerApp, LocalNames.SharpMarkerPlatformWayland, LocalNames.SharpMarkerRendering } )
        {
            var command = new[] { "msbuild", $"src/{project}/{project}.csproj", "-getProperty:SharpMarkerDiagnostics" };
            foreach ( var explicitProperty in new[] { false, true } )
            {
                var arguments = explicitProperty ? command.Concat( ["-p:SharpMarkerDiagnostics=true"] ) : command;
                var result = await ToolProcess
                    .Run( dotnet, arguments, root, environment, cancellation: cancellation )
                    .ConfigureAwait( false );

                Require( result.ExitCode == 0 && result.Output.Trim( ) == (explicitProperty ? "true" : "false"),
                    project + " diagnostic property origin failed: " + result.Output + result.Error );
            }
        }

        foreach ( var marker in Markers )
        {
            if ( ordinary is not null )
            {
                Require( !ContainsChannel( ordinary, marker ), "Ordinary binary contains diagnostics: " + marker );
            }

            if ( diagnostics is not null )
            {
                Require( ContainsChannel( diagnostics, marker ), "Diagnostics positive control is missing: " + marker );
            }
        }
    }

    public static async Task NativeCli( string root, string binary, CancellationToken cancellation = default )
    {
        var versionPrefix = $"{ConfigTokens.BuildInfo.ProductName} {PackageIdentity.ReleaseVersionOf( root )}+";

        using var profile = new TemporaryDirectory( LocalNames.WayscriberCli );
        var environment = new Dictionary<string, string>( StringComparer.Ordinal )
        {
            [PropertyNames.PATH] = "/usr/bin:/bin",
            [PropertyNames.HOME] = profile.Root,
            [ConfigTokens.UiLanguageNames.Override] = ConfigTokens.UiLanguageNames.English,
            [ConfigTokens.EnvironmentNames.XDGCONFIGHOME] = profile.Root + "/config",
            [ConfigTokens.EnvironmentNames.XDGSTATEHOME] = profile.Root + "/state",
            [ConfigTokens.EnvironmentNames.XDGDATAHOME] = profile.Root + "/data"
        };

        var cases = new (string[] Arguments, int Code, string Text)[]
        {
            ([], 0, LocalNames.Help), ([LocalNames.Help], 0, CliOptions.Version), ([LocalNames.Help, CliOptions.Active], 0, CliOptions.Version),
            ([LocalNames.H], 0, CliOptions.Version), ([CliOptions.Version], 0, versionPrefix),
            ([LocalNames.Invalid, CliOptions.Version], 2, "Unknown argument"), ([LocalNames.Invalid], 2, "Unknown argument"),
            ([LocalNames.PrintConfig], 0, "# Source: built-in defaults"),
            ([CliOptions.C, "~/absent.json", LocalNames.PrintConfig], 0, "\"schemaVersion\": 1"), ([LocalNames.Toggle], 3, "Wayscriber is not running"),
            ([LocalNames.Signal], 3, "Wayscriber is not running"), ([LocalNames.A, "--", "extra"], 2, "after --"),
            ([LocalNames.About, CliOptions.Active], 2, "--about cannot be combined"), ([LocalNames.About, CliOptions.Version], 0, versionPrefix),
            ([LocalNames.About], 1, "About")
        };

        foreach ( var (arguments, code, text) in cases )
        {
            var result = await ToolProcess
                .Run( Path.GetFullPath( binary ), arguments, environment: environment, timeout: TimeSpan.FromSeconds( 10 ), cancellation: cancellation )
                .ConfigureAwait( false );

            bool matches;
            if ( arguments is [CliOptions.Version] or [LocalNames.About, CliOptions.Version] )
            {
                matches = result.Output.StartsWith( text, StringComparison.Ordinal );
            }
            else
            {
                matches = (result.Output + result.Error).Contains( text, StringComparison.Ordinal );
            }

            Require( result.ExitCode == code && matches,
                "CLI case failed: " + string.Join( ' ', arguments ) + "\n" + result.Output + result.Error );

            if ( arguments is [CliOptions.Version] )
            {
                Require( Regex.IsMatch( result.Output.Trim( ), LocalNames.AWayscriberS09aF40Z, RegexOptions.CultureInvariant ),
                    "CLI version must identify its exact source commit." );
            }

            if ( arguments.Contains( LocalNames.PrintConfig ) )
            {
                using var config = JsonDocument.Parse( result.Output );
                Require( config
                             .RootElement.GetProperty( LocalNames.SchemaVersion )
                             .GetInt32( ) ==
                         1, "CLI config schema differs." );
            }
        }

        Require( !Directory
            .EnumerateFileSystemEntries( profile.Root )
            .Any( ), "CLI smoke created user state." );
    }

    internal static void Require( bool condition, string message )
    {
        if ( !condition )
        {
            throw new InvalidDataException( message );
        }
    }
}

file static class LocalNames
{
    internal const string A = "-a";

    internal const string About = "--about";

    internal const string AWayscriberS09aF40Z = "\\AWayscriber \\S+\\+[0-9a-f]{40}\\z";

    internal const string H = "-h";

    internal const string Help = "--help";

    internal const string Invalid = "--invalid";

    internal const string PrintConfig = "--print-config";

    internal const string SchemaVersion = "schemaVersion";

    internal const string WayscriberCli = "wayscriber-cli-";

    internal const string SharpMarkerDiagnostics = "SharpMarkerDiagnostics";

    internal const string SharpMarkerPlatformWayland = "SharpMarker.Platform.Wayland";

    internal const string SharpMarkerRendering = "SharpMarker.Rendering";

    internal const string Signal = "--signal";

    internal const string Toggle = "--toggle";
}
