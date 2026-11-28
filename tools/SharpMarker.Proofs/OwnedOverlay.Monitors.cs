using System.Globalization;

namespace SharpMarker.Proofs;

/// <summary>Output changes use each owned compositor's native control API.</summary>
internal sealed partial class OwnedOverlay
{
    private const int TestPatternLeft = 100;

    internal Task PlacePattern( int left, int top, int width, int height )
    {
        if ( Nested is Compositors.ContainerCompositor container )
        {
            return container.PlacePattern( left, top, width, height );
        }

        var name = left == TestPatternLeft ? "test" : "second";

        return Eval( $"hl.window_rule({{name={LuaQuote( name )},match={{class=\"^imv$\"}},float=true," +
                     $"size=\"{width} {height}\",move=\"{left} {top}\"}})" );
    }

    /// <summary>Client readiness where native IPC cannot list layers; subsequent screenshot assertions prove each output's pixels.</summary>
    internal async Task<bool> ApplicationReadyOnOutputs( string[] outputs )
    {
        if ( _application is null || _application.Process.HasExited )
        {
            return false;
        }

        var snapshot = await _application
            .Snapshot( )
            .ConfigureAwait( false );

        return (snapshot.State["Monitors"]?.GetValue<int>( ) ?? 1) >= outputs.Length;
    }

    internal async Task AddOutput( string name, int width, int height, int left, int top = 0, double scale = 1, int transform = 0,
        CancellationToken cancellation = default )
    {
        if ( Nested is Compositors.ContainerCompositor container )
        {
            await container
                .AddOutput( name, width, height, left, top, scale, transform, cancellation )
                .ConfigureAwait( false );

            return;
        }

        await Nested
            .Control( ["output", "create", "headless", name], cancellation )
            .ConfigureAwait( false );

        var rule = $"hl.monitor({{output={LuaQuote( name )},mode=\"{width}x{height}@60\",position=\"{left}x{top}\"," +
                   $"scale={scale.ToString( CultureInfo.InvariantCulture )}" + (transform == 0 ? "" : ",transform=" + transform) + "})";
        await Eval( rule )
            .ConfigureAwait( false );
    }

    internal async Task RemoveOutput( string name, CancellationToken cancellation = default )
    {
        if ( Nested is Compositors.ContainerCompositor container )
        {
            await container
                .RemoveOutput( name, cancellation )
                .ConfigureAwait( false );

            return;
        }

        await Nested
            .Control( ["output", "remove", name], cancellation )
            .ConfigureAwait( false );
    }
}
