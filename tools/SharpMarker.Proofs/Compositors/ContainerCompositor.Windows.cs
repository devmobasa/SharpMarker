using System.Text.Json.Nodes;

namespace SharpMarker.Proofs.Compositors;

internal sealed partial class ContainerCompositor
{
    private const string PatternApplicationPrefix = "sm-proof-pattern-";

    private int _scripts;

    private int _patterns;

    private (int Left, int Top, int Width, int Height)? _patternBounds;

    internal string PatternApplicationId { get; private set; } = "imv";

    internal async Task FocusPatternWithoutPointerWarp( )
    {
        if ( _kind == Sway )
        {
            await SwayCommand( "mouse_warping none" )
                .ConfigureAwait( false );

            await SwayCommand( "[app_id=\"" + PatternApplicationId + "\"] focus" )
                .ConfigureAwait( false );

            return;
        }

        await RunScript( "workspace.activeWindow = workspace.windowList().find(w => w.resourceClass === '" + PatternApplicationId + "');" )
            .ConfigureAwait( false );
    }

    internal async Task<JsonNode?> Query( string what )
    {
        Proof.Require( what == "clients", "The compositor has no native query for " + what );
        if ( _kind == Kwin )
        {
            const string expression = "workspace.windowList().map(w=>({title:w.caption,class:w.resourceClass," +
                                      "output:w.output?w.output.name:null,active:w.active}))";

            return await KwinQuery( expression )
                .ConfigureAwait( false );
        }

        var tree = await Exec( ["swaymsg", "--socket", Environment["SWAYSOCK"], "--raw", "--type", "get_tree"] )
            .ConfigureAwait( false );

        var clients = new JsonArray( );
        CollectWindows( JsonNode.Parse( tree )!, clients );

        return clients;
    }

    internal async Task PlacePattern( int left, int top, int width, int height )
    {
        _patternBounds = (left, top, width, height);
        PatternApplicationId = PatternApplicationPrefix + (++_patterns);
        if ( _kind == Sway )
        {
            var criteria = "[app_id=\"" + PatternApplicationId + "\"]";
            await SwayCommand( "no_focus " + criteria )
                .ConfigureAwait( false );

            foreach ( var command in new[]
                     {
                         "floating enable", "border none", $"resize set width {width} px height {height} px",
                         $"move absolute position {left} px {top} px"
                     } )
            {
                await SwayCommand( "for_window " + criteria + " " + command )
                    .ConfigureAwait( false );
            }

            return;
        }

        var geometry = $"{{x:{left},y:{top},width:{width},height:{height}}}";
        var script = "workspace.windowAdded.connect(function(w) { if (w.resourceClass === '" + PatternApplicationId +
                     "') { w.frameGeometry=" + geometry + "; } });";
        await RunScript( script )
            .ConfigureAwait( false );
    }

    internal async Task SettlePattern( )
    {
        if ( _kind != Sway || _patternBounds is not { } bounds )
        {
            return;
        }

        var criteria = "[app_id=\"" + PatternApplicationId + "\"] ";
        var outputs = await Monitors( )
            .ConfigureAwait( false );

        var target = outputs.First( output => ContainsPatternOrigin( output, bounds.Left, bounds.Top ) )!["name"]!.GetValue<string>( );
        await SwayCommand( criteria + "move container to output " + target )
            .ConfigureAwait( false );

        foreach ( var command in new[]
                 {
                     "floating enable", "border none", $"resize set width {bounds.Width} px height {bounds.Height} px",
                     $"move absolute position {bounds.Left} px {bounds.Top} px"
                 } )
        {
            await SwayCommand( criteria + command )
                .ConfigureAwait( false );
        }
    }

    private static bool ContainsPatternOrigin( JsonNode? output, int left, int top )
    {
        var rect = output!["rect"]!;
        var x = rect["x"]!.GetValue<int>( );
        var y = rect["y"]!.GetValue<int>( );

        return left >= x && top >= y && left < x + rect["width"]!.GetValue<int>( ) && top < y + rect["height"]!.GetValue<int>( );
    }

    private static void CollectWindows( JsonNode node, JsonArray clients )
    {
        if ( node["app_id"] is not null )
        {
            clients.Add( new JsonObject
            {
                ["class"] = node["app_id"]!.DeepClone( ),
                ["title"] = node["name"]?.DeepClone( ),
                ["focused"] = node["focused"]?.DeepClone( ),
                ["rect"] = node["rect"]?.DeepClone( )
            } );
        }

        foreach ( var key in new[] { "nodes", "floating_nodes" } )
        {
            foreach ( var child in node[key]?.AsArray( ) ?? [] )
            {
                CollectWindows( child!, clients );
            }
        }
    }

    private async Task<JsonNode?> KwinQuery( string expression )
    {
        var marker = "SM_PROOF_QUERY_" + (++_scripts) + ":";
        await RunScript( "print('" + marker + "' + JSON.stringify(" + expression + "));" )
            .ConfigureAwait( false );

        var log = await Podman( ["logs", _container] )
            .ConfigureAwait( false );

        var line = log.Split( '\n' ).Last( item => item.Contains( marker, StringComparison.Ordinal ) );

        return JsonNode.Parse( line[(line.IndexOf( marker, StringComparison.Ordinal ) + marker.Length)..] );
    }

    private async Task RunScript( string script )
    {
        var path = Path.Combine( Root, "script-" + (++_scripts) + ".js" );
        await File
            .WriteAllTextAsync( path, script )
            .ConfigureAwait( false );

        var id = (await ExecSession( ["/usr/lib/qt6/bin/qdbus", "org.kde.KWin", "/Scripting", "org.kde.kwin.Scripting.loadScript", path] )
            .ConfigureAwait( false )).Trim( );
        Proof.Require( int.TryParse( id, out var number ) && number >= 0, "KWin refused the private script: " + id );
        await ExecSession( ["/usr/lib/qt6/bin/qdbus", "org.kde.KWin", "/Scripting/Script" + id, "org.kde.kwin.Script.run"] )
            .ConfigureAwait( false );
    }
}
