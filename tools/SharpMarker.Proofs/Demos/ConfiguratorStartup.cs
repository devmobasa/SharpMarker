using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using SharpMarker.Config;
using SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>A fresh companion must accept discovery on its owner pipe while its desktop backend is still starting.</summary>
internal static class ConfiguratorStartup
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.Name,
        "Start the real Settings companion with immediate monitor discovery on a private desktop.", [ProofOptions.AppOption], [], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        var inherited = new Dictionary<string, string> { [SharpMarker.Tooling.PropertyNames.PATH] = Environment.GetEnvironmentVariable( "PATH" ) ?? "" };
        using var profile = new IsolatedProfile( inherited );
        using var processes = new HarnessProcesses( profile.Root, options.Output, inherited );
        var environment = profile.Environment;

        await StartDesktop( profile, processes, cancellation )
            .ConfigureAwait( false );

        var config = Path.Combine( environment[SharpMarker.Config.EnvironmentNames.XDGCONFIGHOME], LocalNames.Configuration );
        await File
            .WriteAllTextAsync( config, "{\"schemaVersion\":1}", cancellation )
            .ConfigureAwait( false );

        var companion = Proof.Companion( options.Application! );
        var command = options.Command( companion )
            .Concat( [ConfiguratorProfileNames.OwnerPipeArgument, CliOptions.Config, config] )
            .ToArray( );
        var child = processes.Spawn( command, LocalNames.Companion, environment, input: true );
        var discovery = MonitorDiscoveryProtocol.Write( new MonitorDiscovery( MonitorDiscoveryProtocol.Version, true, [] ) );

        await child.StandardInput
            .WriteLineAsync( discovery.AsMemory( ), cancellation )
            .ConfigureAwait( false );
        await child.StandardInput
            .FlushAsync( cancellation )
            .ConfigureAwait( false );

        await HarnessWait
            .Until( ( ) => ReadTrace( processes, LocalNames.Companion ).Contains( LocalNames.Ready, StringComparison.Ordinal ), child,
                "Settings ready after early discovery", cancellation: cancellation )
            .ConfigureAwait( false );

        child.StandardInput.Close( );
        await HarnessWait
            .Until( ( ) => child.HasExited, null, "Settings closes with its owner", cancellation: cancellation )
            .ConfigureAwait( false );

        var trace = ReadTrace( processes, LocalNames.Companion );
        Proof.Require( !trace.Contains( LocalNames.Failed, StringComparison.Ordinal ), "Settings reported startup failure: " + trace );

        using var binary = File.OpenRead( companion );
        var digest = Convert.ToHexStringLower( SHA256.HashData( binary ) );

        return new JsonObject
        {
            [LocalNames.Opened] = true,
            [LocalNames.ClosedWithOwner] = true,
            [Receipt.Compositor] = LocalNames.Backend,
            [ProtocolNames.CompanionSha256] = digest
        };
    }

    private static async Task StartDesktop( IsolatedProfile profile, HarnessProcesses processes, CancellationToken cancellation )
    {
        var environment = profile.Environment;
        var runtime = environment[SharpMarker.Tooling.EnvironmentNames.XDGRUNTIMEDIR];
        var busPath = Path.Combine( runtime, LocalNames.Bus );
        environment[SharpMarker.Tooling.EnvironmentNames.DBUSSESSIONBUSADDRESS] = "unix:path=" + busPath;
        environment[SharpMarker.Tooling.EnvironmentNames.WAYLANDDISPLAY] = LocalNames.Socket;
        var bus = processes.Spawn( ["dbus-daemon", "--session", "--nofork", "--address=unix:path=" + busPath], LocalNames.Bus, environment );

        await HarnessWait
            .Until( ( ) => File.Exists( busPath ), bus, "Private bus", cancellation: cancellation )
            .ConfigureAwait( false );

        var weston = processes.Spawn( ["weston", "--backend=headless", "--renderer=pixman", "--xwayland", "--no-config", "--idle-time=0",
            "--socket=" + LocalNames.Socket], LocalNames.Weston, environment );
        await HarnessWait
            .Until( ( ) => ReadDisplay( processes ).Length > 0, weston, "Private Xwayland display", cancellation: cancellation )
            .ConfigureAwait( false );

        environment[LocalNames.Display] = ReadDisplay( processes );
    }

    private static string ReadDisplay( HarnessProcesses processes ) =>
        Regex.Match( ReadTrace( processes, LocalNames.Weston ), LocalNames.DisplayPattern ).Groups[1].Value;

    private static string ReadTrace( HarnessProcesses processes, string name )
    {
        var path = processes.TracePath( name );

        return File.Exists( path ) ? File.ReadAllText( path ) : "";
    }

    private static class LocalNames
    {
        internal const string Name = "configurator-startup";

        internal const string Configuration = "companion-startup.json";

        internal const string Companion = "companion-startup";

        internal const string Ready = "\"event\":\"ready\"";

        internal const string Failed = "\"event\":\"failed\"";

        internal const string Bus = "bus";

        internal const string Weston = "weston";

        internal const string Socket = "companion-startup";

        internal const string Display = "DISPLAY";

        internal const string Backend = "weston-xwayland";

        internal const string DisplayPattern = @"xserver listening on display (:\d+)";

        internal const string Opened = "openedAfterEarlyDiscovery";

        internal const string ClosedWithOwner = "closedWithOwner";
    }
}
