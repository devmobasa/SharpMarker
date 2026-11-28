using System.Globalization;
using System.Text.Json.Nodes;

namespace SharpMarker.Proofs.Compositors;

internal sealed partial class ContainerCompositor
{
    private const int QuarterTurnDegrees = 90;

    private const int KscreenNormalRotation = 1;

    private const int KscreenLeftRotation = 2;

    private const double ScaleTolerance = 0.001;

    internal const string KscreenRefusalFile = "kscreen-refusal.json";

    private const string KscreenDisableFile = "kscreen-disable.json";

    internal async Task AddOutput( string name, int width, int height, int left, int top, double scale, int transform, CancellationToken cancellation )
    {
        if ( _kind == Kwin )
        {
            await ConfigureKwinOutput( name, width, height, left, top, scale, transform, cancellation )
                .ConfigureAwait( false );

            return;
        }

        var outputs = await Monitors( cancellation )
            .ConfigureAwait( false );

        if ( !outputs.Any( output => output?["name"]?.GetValue<string>( ) == name ) )
        {
            await SwayCommand( "create_output", cancellation )
                .ConfigureAwait( false );
        }

        await SwayCommand( $"output {name} enable mode {width}x{height} position {left} {top} " +
                           $"scale {scale.ToString( CultureInfo.InvariantCulture )} transform {transform * QuarterTurnDegrees}", cancellation )
                               .ConfigureAwait( false );
    }

    internal async Task<string> RemoveOutput( string name, CancellationToken cancellation )
    {
        if ( _kind == Sway )
        {
            return await SwayCommand( "output " + name + " disable", cancellation )
                .ConfigureAwait( false );
        }

        var reply = await ExecSession( ["kscreen-doctor", "output." + name + ".disable"], cancellation )
            .ConfigureAwait( false );

        var outputs = await Monitors( cancellation )
            .ConfigureAwait( false );

        var evidence = new JsonObject { ["output"] = name, ["reply"] = reply, ["outputs"] = outputs.DeepClone( ) };
        File.WriteAllText( Path.Combine( Output, KscreenDisableFile ), evidence.ToJsonString( ) );

        return reply;
    }

    private async Task ConfigureKwinOutput( string name, int width, int height, int left, int top, double scale, int transform,
        CancellationToken cancellation )
    {
        var mode = $"{width}x{height}@60";
        var outputs = await Monitors( cancellation )
            .ConfigureAwait( false );

        var output = outputs.Single( item => item?["name"]?.GetValue<string>( ) == name )!;
        if ( !output["modes"]!.AsArray( ).Any( item => item?["name"]?.GetValue<string>( ) == mode ) )
        {
            await ExecSession( ["kscreen-doctor", $"output.{name}.addCustomMode.{width}.{height}.60000.reduced"], cancellation )
                .ConfigureAwait( false );
        }

        var rotation = transform == 0 ? "none" : "left";
        var reply = await ExecSession( ["kscreen-doctor", $"output.{name}.enable", $"output.{name}.mode.{mode}",
            $"output.{name}.scale.{scale.ToString( CultureInfo.InvariantCulture )}", $"output.{name}.position.{left},{top}",
            $"output.{name}.rotation.{rotation}"], cancellation )
                .ConfigureAwait( false );

        var configured = await Monitors( cancellation )
            .ConfigureAwait( false );

        var actual = configured.Single( item => item?["name"]?.GetValue<string>( ) == name )!;
        if ( !IsKwinOutputApplied( actual, width, height, left, top, scale, transform ) )
        {
            var refusal = new JsonObject
            {
                ["requested"] = $"{name} {mode} at {left},{top} scale {scale} rotation {rotation}",
                ["reply"] = reply,
                ["actual"] = actual.DeepClone( )
            };
            File.WriteAllText( Path.Combine( Output, KscreenRefusalFile ), refusal.ToJsonString( ) );

            throw new ProofFailure( "KScreen did not apply the requested output geometry; see " + KscreenRefusalFile + "." );
        }
    }

    private static bool IsKwinOutputApplied( JsonNode actual, int width, int height, int left, int top, double scale, int transform )
    {
        var expectedWidth = transform == 0 ? width : height;
        var expectedHeight = transform == 0 ? height : width;
        var rotation = transform == 0 ? KscreenNormalRotation : KscreenLeftRotation;
        var position = actual["pos"]!;
        var size = actual["size"]!;

        return actual["enabled"]!.GetValue<bool>( ) && Math.Abs( actual["scale"]!.GetValue<double>( ) - scale ) < ScaleTolerance &&
               position["x"]!.GetValue<int>( ) == left && position["y"]!.GetValue<int>( ) == top &&
               size["width"]!.GetValue<int>( ) == expectedWidth && size["height"]!.GetValue<int>( ) == expectedHeight &&
               actual["rotation"]!.GetValue<int>( ) == rotation;
    }

    internal async Task<string> SwayCommand( string command, CancellationToken cancellation = default )
    {
        var result = await Exec( ["swaymsg", "--socket", Environment["SWAYSOCK"], "--raw", command], cancellation )
            .ConfigureAwait( false );

        var replies = JsonNode.Parse( result )!.AsArray( );
        Proof.Require( replies.All( reply => reply?["success"]?.GetValue<bool>( ) == true ), "Sway rejected " + command + ": " + result );

        return result;
    }

    public Task<string> Control( IEnumerable<string> arguments, CancellationToken cancellation = default ) =>
        throw new NotSupportedException( "Hyprland control commands are unavailable on " + _kind );

    public async Task<JsonArray> Monitors( CancellationToken cancellation = default )
    {
        if ( _kind == Kwin )
        {
            var outputs = await ExecSession( ["kscreen-doctor", "--json"], cancellation )
                .ConfigureAwait( false );

            return JsonNode.Parse( outputs )!["outputs"]!.AsArray( );
        }

        var json = await Exec( ["swaymsg", "--socket", Environment["SWAYSOCK"], "--raw", "--type", "get_outputs"], cancellation )
            .ConfigureAwait( false );

        return JsonNode.Parse( json )!.AsArray( );
    }

    private Task<string> ExecSession( IEnumerable<string> command, CancellationToken cancellation = default ) => Exec(
        ["/bin/sh", "-c", "export DBUS_SESSION_BUS_ADDRESS=\"$(cat \"$XDG_RUNTIME_DIR/bus-address\")\"; exec \"$@\"", "private-bus", .. command],
        cancellation );
}
