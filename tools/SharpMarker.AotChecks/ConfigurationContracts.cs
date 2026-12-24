using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.AotChecks;

internal static class ConfigurationContracts
{
    internal static async Task Verify( )
    {
        var root = Directory.CreateTempSubdirectory( "sharp-next-native-config-" );
        try
        {
            var paths = new AppPaths( Path.Combine( root.FullName, "state" ), Path.Combine( root.FullName, "config" ), root.FullName,
                Path.Combine( root.FullName, "data" ) );

            var store = new ConfigurationStore( paths, Path.Combine( root.FullName, "custom.json" ) );
            var config = new AppConfig
            {
                Drawing = new( ) { FontSize = 24 },
                Keybindings = ImmutableDictionary<CommandId, ImmutableArray<string>>.Empty.Add( new( "selection.copy" ), ["Ctrl+C"] )
            };

            if ( !store.Save( config )
                     .Success ||
                 store
                     .Load( )
                     .Config.Keybindings[new( "selection.copy" )][0] !=
                 "Ctrl+C" )
            {
                throw new InvalidOperationException( "Native config round trip failed." );
            }

            var preferences = new UiPreferencesStore( paths, config.Toolbar );
            if ( !preferences.Save( config.Toolbar with { PositionX = 0.75f } )
                     .Success ||
                 preferences.Load( )
                     .Toolbar.PositionX !=
                 0.75f )
            {
                throw new InvalidOperationException( "Native UI preferences failed." );
            }

            await using var watcher = new ConfigurationWatcher( store );
            if ( !store.Save( config with { Drawing = config.Drawing with { FontSize = 32 } } )
                    .Success )
            {
                throw new InvalidOperationException( "Native config publication failed." );
            }

            using var deadline = new CancellationTokenSource( TimeSpan.FromSeconds( 5 ) );
            var result = await watcher.Reloads.ReadAsync( deadline.Token );
            if ( result.Config.Drawing.FontSize != 32 )
            {
                throw new InvalidOperationException( "Native config reload failed." );
            }
        }
        finally
        {
            root.Delete( recursive: true );
        }

        Console.WriteLine( "Native configuration and reload contracts passed." );
    }
}
