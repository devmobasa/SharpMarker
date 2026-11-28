using System.Buffers.Binary;
using System.Diagnostics;
using System.Text.Json.Nodes;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Tooling;

/// <summary>Interactive checks never synthesize input or infer an owner's answer.</summary>
public static class OwnerManual
{
    private static readonly IReadOnlyList<(string Key, string Instruction)> Steps =
    [
        (LocalNames.FractionalExport, "Draw a line. Ctrl+Alt+E saves a native-resolution canvas PNG in the private images folder."),
        (LocalNames.DaemonModelPreserved, "The same line must remain after this fresh show. Draw text or move the toolbar; this show uses SIGUSR1."),
        (LocalNames.RealPortalKeyboardReturn, "Ctrl+O opens the real portal. Cancel the chooser; F1 must open help afterward. Close help."),
        (LocalNames.ConfiguratorKeyboardReturn, "F11 opens settings. Save a status-bar change, close settings, then verify F1 works and the change reloads."),
        (LocalNames.RealClipboard, "Outside the overlay, copy a small PNG. Show it, Ctrl+V pastes objects; test image-as-scene and picker Copy/Paste too."),
        (LocalNames.PortalCapture, "Ctrl+Shift+P uses the real Screenshot portal with direct capture off. Accept or cancel; keyboard must return.")
    ];

    public static async Task<string> Prompt( string text, CancellationToken cancellation )
    {
        Console.Write( text );

        return await Console
                   .In.ReadLineAsync( )
                   .WaitAsync( cancellation )
                   .ConfigureAwait( false ) ??
               throw new OperationCanceledException( "Owner input ended; checks aborted." );
    }

    public static JsonObject Answer( string value ) => new( )
    {
        [LocalNames.Result] = value
                .Trim( )
                .ToLowerInvariant( ) switch
        {
            LocalNames.P => "pass",
            LocalNames.F => "fail",
            LocalNames.S => "pending",
            _ => throw new ArgumentException( "Use p, f or s; unknown answers cannot be marked passed." )
        },
        [LocalNames.OwnerObserved] = true
    };

    public static (int Width, int Height) PngSize( string path )
    {
        using var stream = File.OpenRead( path );
        Span<byte> header = stackalloc byte[24];
        if ( stream.Read( header ) != header.Length ||
             !header[..8]
                 .SequenceEqual( new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 } ) ||
             !header[12..16]
                 .SequenceEqual( "IHDR"u8 ) )
        {
            throw new InvalidDataException( "Expected a PNG with an IHDR header." );
        }

        return (checked(( int ) BinaryPrimitives.ReadUInt32BigEndian( header[16..20] )),
            checked(( int ) BinaryPrimitives.ReadUInt32BigEndian( header[20..24] )));
    }

    public static async Task Run( string binary, string output, string monitor, IReadOnlyDictionary<string, string> inherited, CancellationToken cancellation )
    {
        if ( !OperatingSystem.IsLinux( ) )
        {
            throw new PlatformNotSupportedException( "Manual Wayland checks require Linux." );
        }

        using var budget = new SignalBudget( TimeSpan.FromMinutes( 15 ), cancellation );
        using var profile = new IsolatedProfile( inherited );
        profile.BridgeCompositor( inherited );
        var durable = Path.Combine( Path.GetFullPath( output ), LocalNames.ManualProfile +
                                                                Guid
                                                                    .NewGuid( )
                                                                    .ToString( ConfigTokens.GuidFormats.Compact ) );

        HarnessPreparation.NewDirectory( durable );
        var environment = profile.Environment;
        foreach ( var key in new[]
                 {
                     "HOME", ConfigTokens.EnvironmentNames.XDGCONFIGHOME, ConfigTokens.EnvironmentNames.XDGDATAHOME,
                     ConfigTokens.EnvironmentNames.XDGSTATEHOME, EnvironmentNames.XDGCACHEHOME, "TMPDIR"
                 } )
        {
            var path = Path.Combine( durable, Path.GetFileName( environment[key] ) );
            Directory.CreateDirectory( path );
            File.SetUnixFileMode( path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
            environment[key] = path;
        }

        foreach ( var key in new[] { EnvironmentNames.DBUSSESSIONBUSADDRESS, "DISPLAY", "XAUTHORITY" } )
        {
            if ( inherited.TryGetValue( key, out var value ) )
            {
                environment[key] = value;
            }
        }

        using var processes = new HarnessProcesses( profile.Root, output, inherited );
        var query = await ToolProcess
            .Run( PathNames.Hyprctl, [CliOptions.J, "monitors"], environment: environment, timeout: TimeSpan.FromSeconds( 5 ), cancellation: budget.Token )
            .ConfigureAwait( false );

        if ( query.ExitCode != 0 )
        {
            throw new IOException( "Manual checks cannot query the selected compositor: " + query.Error );
        }

        var selected = MonitorGeometry.Validate( JsonNode.Parse( query.Output )!.AsArray( ), monitor, physical: true );
        var expected = (( int ) ReceiptValues.Number( selected[PropertyNames.Width] ), ( int ) ReceiptValues.Number( selected[PropertyNames.Height] ));
        var images = Path.Combine( durable, LocalNames.Images );
        Directory.CreateDirectory( images );
        var config = Path.Combine( durable, LocalNames.SettingsJson );
        await PhysicalMeasurement
            .WriteReceipt( config,
                new JsonObject
                {
                    [PropertyNames.SchemaVersion] = 1,
                    [PropertyNames.Overlay] = new JsonObject { [PropertyNames.PreferredOutput] = monitor },
                    [LocalNames.Capture] =
                        new JsonObject
                        {
                            [PropertyNames.ScreenshotDirectory] = images,
                            [PropertyNames.CopyToClipboard] = false,
                            [PropertyNames.AllowPortalFallback] = true
                        },
                    [LocalNames.Performance] = new JsonObject { [LocalNames.PreferFractionalScaling] = true },
                    [PropertyNames.Session] = new JsonObject { [PropertyNames.Save] = true, [PropertyNames.AutosaveSeconds] = 1 }
                }, budget.Token )
            .ConfigureAwait( false );

        File.SetUnixFileMode( config, UnixFileMode.UserRead | UnixFileMode.UserWrite );
        environment[EnvironmentNames.WAYLANDDEBUG] = "client";

        // The portal step needs the real Screenshot portal, so direct capture is turned off for this application.
        environment[EnvironmentNames.WAYSCRIBERCAPTURE] = "portal";
        var session = Path.Combine( durable, LocalNames.OwnerCheckWayscriber );
        var app = processes.Spawn( [binary, LocalNames.Daemon, WidgetCommands.Config, config, WidgetCommands.Session, session], LocalNames.ManualApp,
            environment, wire: true );

        var results = new JsonObject( );
        try
        {
            await Task
                .Delay( 600, budget.Token )
                .ConfigureAwait( false );

            foreach ( var (key, instruction) in Steps )
            {
                if ( app.HasExited )
                {
                    throw new IOException( "Manual daemon exited; inspect manual-app.trace." );
                }

                Console.WriteLine( "\n" + instruction );
                await Prompt( key == LocalNames.RealClipboard ? "Copy the PNG while hidden, then Enter to show: " : "Enter to show the private overlay: ",
                        budget.Token )
                    .ConfigureAwait( false );

                processes.Signal( app, HarnessSignal.Activate );
                Console.WriteLine( "When finished, close dialogs and press Escape until hidden. Return to this terminal." );
                var result = Answer( await Prompt( "Result: p = passed, f = failed, s = skipped: ", budget.Token )
                    .ConfigureAwait( false ) );

                if ( key == LocalNames.FractionalExport && result[LocalNames.Result]!.GetValue<string>( ) == LocalNames.Pass )
                {
                    VerifyExport( result, images, expected );
                }

                results[key] = result;
                await PhysicalMeasurement
                    .WriteReceipt( Path.Combine( output, PathNames.OwnerChecksJson ), results, budget.Token )
                    .ConfigureAwait( false );
            }

            processes.Signal( app );
            await app
                .WaitForExitAsync( budget.Token )
                .WaitAsync( TimeSpan.FromSeconds( 40 ), budget.Token )
                .ConfigureAwait( false );

            results[LocalNames.SigtermSaved] = new JsonObject
            {
                [LocalNames.Result] = app.ExitCode == 0 && File.Exists( session ) ? "pass" : "fail",
                [ProtocolNames.ExitCode] = app.ExitCode,
                [LocalNames.SessionCreated] = File.Exists( session )
            };
        }
        finally
        {
            if ( !app.HasExited )
            {
                processes.Signal( app );
                try
                {
                    await app
                        .WaitForExitAsync( )
                        .WaitAsync( TimeSpan.FromSeconds( 40 ) )
                        .ConfigureAwait( false );
                }
                catch ( TimeoutException )
                {
                    processes.Stop( app );
                }
            }

            await PhysicalMeasurement
                .WriteReceipt( Path.Combine( output, PathNames.OwnerChecksJson ), results, CancellationToken.None )
                .ConfigureAwait( false );
        }
    }

    private static void VerifyExport( JsonObject result, string images, (int Width, int Height) expected )
    {
        var file = Directory
            .EnumerateFiles( images, "*.png" )
            .OrderByDescending( File.GetLastWriteTimeUtc )
            .FirstOrDefault( );

        if ( file is null )
        {
            result[LocalNames.Result] = "fail";
            result[PropertyNames.Reason] = "No exported PNG found";

            return;
        }

        var dimensions = PngSize( file );
        result[LocalNames.Dimensions] = new JsonArray( dimensions.Width, dimensions.Height );
        result[LocalNames.ExpectedDimensions] = new JsonArray( expected.Width, expected.Height );
        result[LocalNames.Result] = dimensions == expected ? "pass" : "fail";
    }
}

file static class LocalNames
{
    internal const string Capture = "capture";

    internal const string ConfiguratorKeyboardReturn = "configurator_keyboard_return";

    internal const string Daemon = "--daemon";

    internal const string DaemonModelPreserved = "daemon_model_preserved";

    internal const string Dimensions = "dimensions";

    internal const string ExpectedDimensions = "expected_dimensions";

    internal const string F = "f";

    internal const string FractionalExport = "fractional_export";

    internal const string Images = "images";

    internal const string ManualApp = "manual-app";

    internal const string ManualProfile = "manual-profile-";

    internal const string OwnerCheckWayscriber = "owner-check.wayscriber";

    internal const string OwnerObserved = "owner_observed";

    internal const string P = "p";

    internal const string Pass = "pass";

    internal const string Performance = "performance";

    internal const string PortalCapture = "portal_capture";

    internal const string PreferFractionalScaling = "preferFractionalScaling";

    internal const string RealClipboard = "real_clipboard";

    internal const string RealPortalKeyboardReturn = "real_portal_keyboard_return";

    internal const string Result = "result";

    internal const string S = "s";

    internal const string SessionCreated = "session_created";

    internal const string SettingsJson = "settings.json";

    internal const string SigtermSaved = "sigterm_saved";
}
