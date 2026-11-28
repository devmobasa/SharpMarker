using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using static SharpMarker.Tooling.ReceiptValues;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Tooling;

public static partial class PhysicalMeasurement
{
    public static (int Width, int Height) BufferSize( string trace, int surface )
    {
        var buffers = Regex
            .Matches( trace, RegexPatterns.WlShmPoolDCreateBufferNewIdWlBufferDSDSDSD )
            .GroupBy( match => match.Groups[1].Value )
            .ToDictionary( group => group.Key, group => (int.Parse( group
                .Last( )
                .Groups[2].Value, CultureInfo.InvariantCulture ), int.Parse( group
                .Last( )
                .Groups[3].Value, CultureInfo.InvariantCulture )) );

        var attached = Regex
            .Matches( trace, $@"wl_surface[#@]{surface}\.attach\(wl_buffer[#@](\d+)," )
            .LastOrDefault( );

        if ( attached is null || !buffers.TryGetValue( attached.Groups[1].Value, out var dimensions ) )
        {
            throw new InvalidDataException( "No attached overlay buffer dimensions in the trace." );
        }

        return dimensions;
    }

    public static async Task<JsonObject> Run( MeasurementRequest request, CancellationToken cancellation = default )
    {
        var names = Gestures( request );

        Directory.CreateDirectory( request.Output );
        using var budget = new SignalBudget( TimeSpan.FromSeconds( 90 ), cancellation );
        using var profile = new IsolatedProfile( request.CompositorEnvironment );
        profile.BridgeCompositor( request.CompositorEnvironment );
        using var processes = new HarnessProcesses( profile.Root, request.Output, request.CompositorEnvironment );
        var environment = profile.Environment;
        foreach ( var (key, value) in processes.OwnedEnvironment( environment ) )
        {
            environment[key] = value;
        }

        async Task<JsonNode> Control( params string[] args )
        {
            var result = await ToolProcess
                .Run( PathNames.Hyprctl, args, profile.Root, environment, TimeSpan.FromSeconds( 5 ), budget.Token )
                .ConfigureAwait( false );

            if ( result.ExitCode != 0 )
            {
                throw new IOException( "Compositor query failed: " + result.Error );
            }

            return JsonNode.Parse( result.Output ) ?? throw new InvalidDataException( "Empty compositor query." );
        }

        var monitors = (await Control( CliOptions.J, "monitors" )
            .ConfigureAwait( false )).AsArray( );

        var monitor = MonitorGeometry.Validate( monitors, request.Monitor, request.PhysicalDisplay );
        var original = (await Control( CliOptions.J, "cursorpos" )
            .ConfigureAwait( false )).AsObject( );

        var originalTarget = MonitorGeometry.Cursor( monitors, Number( original[PropertyNames.X] ), Number( original[PropertyNames.Y] ) );
        var width = MonitorGeometry.Logical( Number( monitor[PropertyNames.Width] ), Number( monitor[PropertyNames.Scale] ) );
        var height = MonitorGeometry.Logical( Number( monitor[PropertyNames.Height] ), Number( monitor[PropertyNames.Scale] ) );
        var runtime = environment[EnvironmentNames.XDGRUNTIMEDIR];
        environment[EnvironmentNames.DBUSSESSIONBUSADDRESS] = "unix:path=" + Path.Combine( runtime, PathNames.Bus );
        var bus = processes.Spawn(
        [
            WidgetCommands.DbusDaemon, WidgetCommands.Session, WidgetCommands.Nofork,
            WidgetCommands.Address + environment[EnvironmentNames.DBUSSESSIONBUSADDRESS]
        ], "bus", environment );

        await HarnessWait
            .Until( ( ) => File.Exists( Path.Combine( runtime, PathNames.Bus ) ), bus, "Private bus", cancellation: budget.Token )
            .ConfigureAwait( false );

        var device = processes.Spawn( [
            request.Pointer, width.ToString( CultureInfo.InvariantCulture ), height.ToString( CultureInfo.InvariantCulture ),
            request.Monitor
        ], "pointer", environment, input: true );

        Process? app = null;
        var tracePath = "";
        EscapeTrace? escape = null;

        void RequireAlive( ) => RequireApp( app, escape );

        // Checked before every input; the tracker scans only appended trace bytes while ownership is already proven.
        var ownership = new OverlayOwnershipTracker( request.Monitor, width, height );

        OverlayReadiness Readiness( ) => ownership.Current( tracePath );

        var pointer = new PointerDevice( device, processes.TracePath( "pointer" ), Readiness, RequireAlive );
        var gestures = new JsonObject( );
        var receipt = CreateReceipt( request, monitor, width, height, gestures );
        Exception? failure = null;
        try
        {
            await pointer
                .Calibrate( $"warp {width / 2} {height / 2}", budget.Token )
                .ConfigureAwait( false );

            await pointer
                .Barrier( budget.Token )
                .ConfigureAwait( false );

            var focused = MonitorGeometry.Validate( (await Control( CliOptions.J, "monitors" )
                .ConfigureAwait( false )).AsArray( ), request.Monitor, request.PhysicalDisplay );

            var cursor = await Control( CliOptions.J, "cursorpos" )
                .ConfigureAwait( false );

            if ( !Flag( focused[PropertyNames.Focused] ) ||
                 Math.Abs( Number( cursor[PropertyNames.X] ) - Number( monitor[PropertyNames.X] ) - width / 2 ) > 2 ||
                 Math.Abs( Number( cursor[PropertyNames.Y] ) - Number( monitor[PropertyNames.Y] ) - height / 2 ) > 2 )
            {
                throw new BaselineAborted( "The selected output did not acquire the pointer and focus." );
            }

            await pointer
                .Calibrate( WidgetCommands.ModsNone, budget.Token )
                .ConfigureAwait( false );

            await pointer
                .Barrier( budget.Token )
                .ConfigureAwait( false );

            foreach ( var gesture in names )
            {
                var appEnvironment = new Dictionary<string, string>( environment, StringComparer.Ordinal );
                foreach ( var key in new[]
                         {
                             "HOME", ConfigTokens.EnvironmentNames.XDGCONFIGHOME, ConfigTokens.EnvironmentNames.XDGDATAHOME,
                             ConfigTokens.EnvironmentNames.XDGSTATEHOME, EnvironmentNames.XDGCACHEHOME
                         } )
                {
                    var path = Directory.CreateDirectory( Path.Combine( environment[key], gesture ) ).FullName;

                    if ( OperatingSystem.IsLinux( ) )
                    {
                        File.SetUnixFileMode( path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
                    }

                    appEnvironment[key] = path;
                }

                IsolatedProfile.MarkToured( appEnvironment[ConfigTokens.EnvironmentNames.XDGSTATEHOME] );

                app = await StartOverlay( request, processes, gesture, appEnvironment, width, height,
                        budget.Token )
                    .ConfigureAwait( false );

                tracePath = processes.TracePath( gesture, wire: true );
                escape = request.PhysicalDisplay ? new EscapeTrace( tracePath ) : null;
                await HarnessWait
                    .Until( ( ) =>
                    {
                        RequireAlive( );

                        return Readiness( ).KeyboardOwned;
                    }, app, "Overlay mapping and keyboard enter", TimeSpan.FromSeconds( 5 ), budget.Token )
                    .ConfigureAwait( false );

                await pointer
                    .Send( WidgetCommands.Warp800500, budget.Token )
                    .ConfigureAwait( false );

                await pointer
                    .Barrier( budget.Token )
                    .ConfigureAwait( false );

                await Screenshot( request, environment, gesture + CliOptions.Before, budget.Token )
                    .ConfigureAwait( false );

                if ( gesture == TokenNames.Spotlight )
                {
                    await pointer
                        .Send( WidgetCommands.KeyF, budget.Token )
                        .ConfigureAwait( false );

                    await pointer
                        .Barrier( budget.Token )
                        .ConfigureAwait( false );
                }

                if ( gesture is TokenNames.Zoom or TokenNames.Pan )
                {
                    await WarmView( request, pointer, app, tracePath, width, height,
                            budget.Token )
                        .ConfigureAwait( false );
                }

                if ( gesture == TokenNames.Zoom )
                {
                    await pointer
                        .Send( WidgetCommands.ModsCtrlAlt, budget.Token )
                        .ConfigureAwait( false );
                }

                await pointer
                    .Send( BaselineGestures.Prepare( gesture ), budget.Token )
                    .ConfigureAwait( false );

                if ( gesture == TokenNames.Spotlight )
                {
                    for ( var step = 0; step < 40; step++ )
                    {
                        await pointer
                            .Motion( $"warp {600 + step % 2} 450", budget.Token )
                            .ConfigureAwait( false );

                        await Task
                            .Delay( 12, budget.Token )
                            .ConfigureAwait( false );
                    }
                }

                await Task
                    .Delay( 200, budget.Token )
                    .ConfigureAwait( false );

                var start = await pointer
                    .Barrier( budget.Token )
                    .ConfigureAwait( false );

                pointer.ResetMotion( );
                var rssBefore = Rss( app );
                var pressureBefore = MachinePressure.Sample( );
                var motions = 0;
                var began = Stopwatch.GetTimestamp( );
                while ( Stopwatch.GetElapsedTime( began ) < TimeSpan.FromSeconds( 5 ) )
                {
                    // The helper's scroll is positive downward and a notch up zooms in, so each pair zooms in, then back out.
                    var motion = gesture == TokenNames.Zoom ? "scroll " + (motions % 2 == 0 ? "-1" : "1") : MotionCommand( gesture, motions );
                    await pointer
                        .Motion( motion, budget.Token )
                        .ConfigureAwait( false );

                    motions++;
                    await Task
                        .Delay( 12, budget.Token )
                        .ConfigureAwait( false );
                }

                var injection = pointer.InjectionReceipt( );
                var pressureAfter = MachinePressure.Sample( );
                var end = await pointer
                    .Barrier( budget.Token )
                    .ConfigureAwait( false );

                var rssAfter = Rss( app );
                await pointer
                    .Send( WidgetCommands.ModsNoneUpUpMiddleUpRight, budget.Token )
                    .ConfigureAwait( false );

                await pointer
                    .Barrier( budget.Token )
                    .ConfigureAwait( false );

                await Task
                    .Delay( 300, budget.Token )
                    .ConfigureAwait( false );

                var settled = await pointer
                    .Barrier( budget.Token )
                    .ConfigureAwait( false );

                await Screenshot( request, environment, gesture + CliOptions.After, budget.Token )
                    .ConfigureAwait( false );

                processes.Stop( app );
                app = null;
                escape = null;
                var result = Analyze( request, processes, tracePath, gesture, start, end,
                    settled, monitor );

                result[PropertyNames.Injection] = injection;
                result[ProtocolNames.PsiStart] = pressureBefore;
                result[ProtocolNames.PsiEnd] = pressureAfter;
                result[ProtocolNames.InputMotions] = motions;
                result[ProtocolNames.RssBeforeKib] = rssBefore;
                result[ProtocolNames.RssAfterKib] = rssAfter;
                result[ProtocolNames.MeasurementWindowS] = new JsonArray( start, end );
                gestures[gesture] = result;
                receipt[PropertyNames.Complete] = gestures.Count == names.Length;
                receipt[ProtocolNames.CadenceEligible] = gestures.All( pair => Flag( pair
                    .Value?[PropertyNames.Injection]?[ProtocolNames.CadenceEligible] ) );

                await WriteReceipt( Path.Combine( request.Output, PathNames.ResultsJson ), receipt, budget.Token )
                    .ConfigureAwait( false );

                Console.WriteLine( gesture + " " + result.ToJsonString( ) );
            }
        }
        catch ( Exception error )
        {
            failure = error;

            throw;
        }
        finally
        {
            // Input is released before the cursor is restored. A failed restore is reported together with any run failure.
            await HarnessCleanup
                .Finish( failure, ( ) => pointer
                    .DisposeAsync( )
                    .AsTask( ), ( ) => RestoreCursor( request, processes, environment, originalTarget, original ) )
                .ConfigureAwait( false );
        }

        return receipt;
    }

    private static async Task RestoreCursor( MeasurementRequest request, HarnessProcesses processes, IReadOnlyDictionary<string, string> environment,
        CursorTarget originalTarget, JsonObject original )
    {
        using var restoreBudget = new CancellationTokenSource( TimeSpan.FromSeconds( 20 ) );
        var restore = await CursorRestorer
            .Restore( originalTarget, Number( original[PropertyNames.X] ), Number( original[PropertyNames.Y] ), async ( target, token ) =>
            {
                var restoreDevice = processes.Spawn( [
                        request.Pointer, target.Width.ToString( CultureInfo.InvariantCulture ),
                        target.Height.ToString( CultureInfo.InvariantCulture ), target.Output
                    ], ProtocolNames.Restore +
                       Guid
                           .NewGuid( )
                           .ToString( ConfigTokens.GuidFormats.Compact ), environment, input: true );

                await restoreDevice
                    .StandardInput.WriteLineAsync( $"warp {Math.Round( target.X, MidpointRounding.AwayFromZero )} " +
                                                   Math
                                                       .Round( target.Y, MidpointRounding.AwayFromZero )
                                                       .ToString( CultureInfo.InvariantCulture ) )
                    .ConfigureAwait( false );

                restoreDevice.StandardInput.Close( );
                await restoreDevice
                    .WaitForExitAsync( token )
                    .WaitAsync( TimeSpan.FromSeconds( 5 ), token )
                    .ConfigureAwait( false );

                return new CommandResult( restoreDevice.ExitCode, "", "" );
            }, async token =>
            {
                var actual = await ToolProcess
                    .Run( PathNames.Hyprctl, [CliOptions.J, "cursorpos"], environment: environment, timeout: TimeSpan.FromSeconds( 5 ), cancellation: token )
                    .ConfigureAwait( false );

                if ( actual.ExitCode != 0 )
                {
                    throw new IOException( "Cursor query failed during restoration." );
                }

                return JsonNode.Parse( actual.Output )!.AsObject( );
            }, restoreBudget.Token )
            .ConfigureAwait( false );

        await WriteReceipt( Path.Combine( request.Output, PathNames.CursorRestoreJson ), restore, CancellationToken.None )
            .ConfigureAwait( false );

        RequireCursorRestored( restore );
    }

    private static void RequireApp( Process? app, EscapeTrace? escape )
    {
        if ( app is not null && (app.HasExited || escape?.Read( ) == true) )
        {
            throw new BaselineAborted( "Overlay exited or Escape was pressed; gestures aborted." );
        }
    }

    private static JsonObject CreateReceipt( MeasurementRequest request, JsonObject monitor, int width, int height, JsonObject gestures )
    {
        var receipt = request
            .Provenance.DeepClone( )
            .AsObject( );

        receipt[ProtocolNames.PhysicalDisplay] = request.PhysicalDisplay;
        receipt[PropertyNames.Complete] = false;
        receipt[PropertyNames.Application] = TokenNames.Next;
        receipt[PropertyNames.Shapes] = request.Shapes;
        receipt[PropertyNames.Fractional] = request.Fractional;
        receipt[ProtocolNames.FinishedToolbar] = request.FinishedToolbar;
        receipt[PropertyNames.Output] = monitor.DeepClone( );
        receipt[ProtocolNames.LogicalSize] = new JsonArray( width, height );
        receipt[ProtocolNames.GestureDurationS] = 5;
        receipt[ProtocolNames.ToolbarLayout] = "Regular";
        receipt[ProtocolNames.ProtocolTraceStorage] = "tmpfs; archived after owned processes stop";
        receipt[ProtocolNames.CadenceAttribution] = false;
        receipt[ProtocolNames.StartupSettleS] = 0;
        receipt[ProtocolNames.GcNote] = "Per-gesture frame counters.";
        receipt[PropertyNames.Gestures] = gestures;
        receipt[ProtocolNames.ToolbarConfiguration] = Settings( request )[PropertyNames.Toolbar]!.DeepClone( );

        return receipt;
    }
}
