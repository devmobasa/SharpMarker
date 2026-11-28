using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal static class CheckboxCommands
{
    internal static Outcome Toggle( InteractionRuntime owner )
    {
        if ( owner.Text.Active is { } editor )
        {
            return editor.ToggleCheckbox( );
        }

        var state = owner.State;
        var selection = SceneIndex.For( state.Scene )
            .ExpandGroups( state.Selection )
            .ToHashSet( );

        var texts = state.Scene.Shapes
            .Where( shape => IsUsableText( owner, shape, selection ) )
            .ToArray( );

        if ( texts.Length == 0 )
        {
            state.Notices.Tell( owner.UiText.CommandPanel.Lists[TextListKey.NoText] );
            owner.Publisher.WarnSkippedLocks( );

            return Outcome.Consumed;
        }

        var replacements = texts.ToDictionary( shape => shape.Id, shape => TextListMarkers.ToggleShape( TextKind.Content( shape ).Text ) );
        if ( replacements.Values.Any( text => text.Length > TextLimits.MaximumCharacters ) )
        {
            state.Notices.Tell( owner.UiText.CommandPanel.Lists[TextListKey.TooLong] );

            return Outcome.Consumed;
        }

        var changed = SceneEdits.Transform( state.Scene, state.Selection, shape => ReplaceText( state, shape, replacements ) );
        var label = owner.Commands.Get( CommandNames.ToggleCheckbox ).Label;
        var result = owner.Publisher.Apply( changed, label );
        owner.Publisher.WarnSkippedLocks( );

        return result;
    }

    private static bool IsUsableText( InteractionRuntime owner, Shape shape, IReadOnlySet<ShapeId> selection ) =>
        selection.Contains( shape.Id ) && owner.Styles.IsEditableShape( shape ) &&
        owner.State.Kinds.For( shape ).Capabilities.HasFlag( ShapeCapabilities.Text ) && !string.IsNullOrWhiteSpace( TextKind.Content( shape ).Text );

    private static Shape ReplaceText( AppState state, Shape shape, IReadOnlyDictionary<ShapeId, string> replacements )
    {
        if ( !replacements.TryGetValue( shape.Id, out var text ) )
        {
            return shape;
        }

        return state.Kinds.For( shape ).SetProperty( shape, new( DrawingPropertyNames.Text ), new PropertyValue.Text( text ), state.ShapeContext );
    }
}
