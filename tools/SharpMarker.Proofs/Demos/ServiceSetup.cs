using System.Security.Cryptography;
using System.Text.Json.Nodes;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

internal static class ServiceSetup
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.ServiceSetup,
        "Background setup through Settings on an owned compositor with fake systemctl.", [ProofOptions.AppOption], [], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken stop )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 900, cancellation: stop )
            .ConfigureAwait( false );

        await overlay
            .Xwayland( stop )
            .ConfigureAwait( false );

        await overlay
            .Point( "mods none", stop )
            .ConfigureAwait( false );

        var folder = Directory.CreateDirectory( overlay.Private( "HOME", "bin" ) ).FullName;

        var fake = Path.Combine( folder, LocalNames.Systemctl );
        await File
            .WriteAllTextAsync( fake, """
                                      #!/bin/sh
                                      printf '%s\n' "$*" >> "$HOME/systemctl.calls"
                                      if [ "$2" = show ]; then printf 'LoadState=not-found\nUnitFileState=\nActiveState=inactive\n'; fi
                                      """, stop )
            .ConfigureAwait( false );

        if ( !OperatingSystem.IsLinux( ) )
        {
            throw new PlatformNotSupportedException( "Owned compositor proofs require Linux." );
        }

        File.SetUnixFileMode( fake, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        var extra = new Dictionary<string, string>
        {
            [ToolingTokens.PropertyNames.PATH] = folder + ":" + overlay.Environment[ToolingTokens.PropertyNames.PATH]
        };

        var companion = Proof.Companion( options.Application! );
        var app = await overlay
            .Launch( "settings", [], extra, diagnostics: false, mapped: false, application: companion,
                cancellation: stop )
            .ConfigureAwait( false );

        const string title = "Wayscriber · Settings";
        await OwnedOverlay
            .WaitAsync( async ( ) => await overlay
                .Window( title )
                .ConfigureAwait( false ) is not null, app.Process, "Settings window", cancellation: stop )
            .ConfigureAwait( false );

        var window = (await overlay
            .Window( title )
            .ConfigureAwait( false ))!;

        var windowClass = window[PropertyNames.Class]!.GetValue<string>( );
        var x = window[PropertyNames.At]![0]!.GetValue<int>( );
        var y = window[PropertyNames.At]![1]!.GetValue<int>( );
        await Task
            .Delay( 500, stop )
            .ConfigureAwait( false );

        await overlay
            .Point( $"click {x + 80} {y + 110}", stop )
            .ConfigureAwait( false );

        await overlay
            .Point( $"click {x + 80} {y + 550}", stop )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.NavigationPng )
            .ConfigureAwait( false );

        var calls = overlay.Private( "HOME", LocalNames.SystemctlCalls );
        await OwnedOverlay
            .Wait( ( ) => File.Exists( calls ), app.Process, "Background status query", cancellation: stop )
            .ConfigureAwait( false );

        await Task
            .Delay( 300, stop )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.BackgroundPng )
            .ConfigureAwait( false );

        var unit = overlay.Private( ConfigTokens.EnvironmentNames.XDGCONFIGHOME, LocalNames.SystemdUserWayscriberService );
        var desktop = overlay.Private( ConfigTokens.EnvironmentNames.XDGDATAHOME, LocalNames.ApplicationsWayscriberDesktop );
        await overlay
            .Shortcut( windowClass, ConfigTokens.PropertyNames.Tab )
            .ConfigureAwait( false );

        await overlay
            .Shortcut( windowClass, ConfigTokens.PropertyNames.Tab )
            .ConfigureAwait( false );

        await overlay
            .Shortcut( windowClass, PropertyNames.Return )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => File.Exists( unit ) &&
                          File
                              .ReadAllText( calls )
                              .Contains( "enable --now", StringComparison.Ordinal ), app.Process, "Install, enable and start service", cancellation: stop )
            .ConfigureAwait( false );

        await Pause( stop )
            .ConfigureAwait( false );

        await overlay
            .Shortcut( windowClass, ConfigTokens.PropertyNames.Tab )
            .ConfigureAwait( false );

        await overlay
            .Shortcut( windowClass, ConfigTokens.PropertyNames.Tab )
            .ConfigureAwait( false );

        await overlay
            .Shortcut( windowClass, PropertyNames.Space )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => !File.Exists( unit ), app.Process, "Service undo", cancellation: stop )
            .ConfigureAwait( false );

        await Pause( stop )
            .ConfigureAwait( false );

        await overlay
            .Shortcut( windowClass, ConfigTokens.PropertyNames.Tab )
            .ConfigureAwait( false );

        await overlay
            .Shortcut( windowClass, PropertyNames.Return )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => File.Exists( desktop ), app.Process, "Desktop entry installation", cancellation: stop )
            .ConfigureAwait( false );

        await Pause( stop )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.DesktopInstalledPng )
            .ConfigureAwait( false );

        await overlay
            .Shortcut( windowClass, ConfigTokens.PropertyNames.Tab )
            .ConfigureAwait( false );

        await overlay
            .Shortcut( windowClass, PropertyNames.Space )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => !File.Exists( desktop ), app.Process, "Desktop entry undo", cancellation: stop )
            .ConfigureAwait( false );

        await overlay
            .Shortcut( windowClass, ConfigTokens.PropertyNames.Tab, "SHIFT" )
            .ConfigureAwait( false );

        await Pause( stop )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.RemovedPng )
            .ConfigureAwait( false );

        var log = File.ReadAllLines( calls );
        Proof.Require( log.Contains( "--user disable --now wayscriber.service" ), "Removal must stop and disable the managed service." );
        Proof.Require( !Directory.Exists( unit + LocalNames.WayscriberSetup ) && !Directory.Exists( desktop + LocalNames.WayscriberSetup ),
            "Successful removal must consume the private undo data." );

        return new JsonObject
        {
            [ProtocolNames.OwnedOutput] = "TEST",
            [LocalNames.FakeSystemctl] = true,
            [ProtocolNames.CompanionSha256] = Convert.ToHexStringLower( SHA256.HashData( await File
                .ReadAllBytesAsync( companion, stop )
                .ConfigureAwait( false ) ) ),
            [LocalNames.ServiceInstallEnableAndUndo] = true,
            [LocalNames.DesktopInstallAndUndo] = true,
            [LocalNames.KeyboardSpaceEnterTabShiftTab] = true,
            [LocalNames.ProtocolNamesSystemctlCalls] = new JsonArray( log
                .Select( line => JsonValue.Create( line ) )
                .ToArray( ) )
        };
    }

    private static Task Pause( CancellationToken stop ) => Task.Delay( 500, stop );
}

file static class LocalNames
{
    internal const string ApplicationsWayscriberDesktop = "applications/wayscriber.desktop";

    internal const string BackgroundPng = "background.png";

    internal const string DesktopInstallAndUndo = "desktop_install_and_undo";

    internal const string DesktopInstalledPng = "desktop-installed.png";

    internal const string FakeSystemctl = "fake_systemctl";

    internal const string KeyboardSpaceEnterTabShiftTab = "keyboard_space_enter_tab_shift_tab";

    internal const string NavigationPng = "navigation.png";

    internal const string ProtocolNamesSystemctlCalls = "systemctl_calls";

    internal const string RemovedPng = "removed.png";

    internal const string ServiceInstallEnableAndUndo = "service_install_enable_and_undo";

    internal const string ServiceSetup = "service-setup";

    internal const string WayscriberSetup = ".wayscriber-setup";

    internal const string Systemctl = "systemctl";

    internal const string SystemctlCalls = "systemctl.calls";

    internal const string SystemdUserWayscriberService = "systemd/user/wayscriber.service";
}
