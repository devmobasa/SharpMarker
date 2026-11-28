using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

internal sealed partial class KeybindingEditor
{
    internal ImmutableArray<ShapeKeySuggestion> SuggestShapeKeys( ) =>
    [
        Suggest( CommandIds.ToolLine, ShapeKeyNames.Line ),
        Suggest( CommandIds.ToolArrow, ShapeKeyNames.Arrow ),
        Suggest( CommandIds.ToolRectangle, ShapeKeyNames.Rectangle ),
        Suggest( CommandIds.ToolEllipse, ShapeKeyNames.Ellipse ),
        Suggest( CommandIds.ToolPolygon, ShapeKeyNames.Polygon )
    ];

    private ShapeKeySuggestion Suggest( string id, string key )
    {
        var command = new CommandId( id );
        var entry = Find( command );
        var bound = entry is { IsUnbound: false };
        var identity = ChordText.Parse( key ).Identity;
        var owners = CommandSpecifications.All
            .Where( other => KeybindingConflicts.Effective( Config, other ).Any( chord => ChordText.Parse( chord ).Identity == identity ) )
            .Select( other => other.Id );

        return new( command, key, bound, [.. owners] );
    }

    internal AppConfig ApplyShapeKeys( )
    {
        var config = Config;
        foreach ( var suggestion in SuggestShapeKeys( ).Where( suggestion => suggestion.CanAssign ) )
        {
            var edit = new KeybindingEditor( config ).Add( suggestion.Command, suggestion.Key );
            if ( !edit.IsPending )
            {
                config = edit.Config;
            }
        }

        return config;
    }
}

internal sealed record ShapeKeySuggestion( CommandId Command, string Key, bool AlreadyBound, ImmutableArray<CommandId> Owners )
{
    internal bool CanAssign => !AlreadyBound && Owners.IsEmpty;
}

file static class ShapeKeyNames
{
    internal const string Line = "L";

    internal const string Arrow = "A";

    internal const string Rectangle = "R";

    internal const string Ellipse = "O";

    internal const string Polygon = "P";
}
