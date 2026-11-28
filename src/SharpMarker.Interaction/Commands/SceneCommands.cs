using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class SceneCommands
{
    private readonly InteractionRuntime _owner;

    internal SceneCommands( InteractionRuntime owner )
    {
        _owner = owner;
        TouchView = new( owner );
    }

    internal TouchViewGesture TouchView { get; }

    private AppState State => _owner.State;

    private InputRouter Router => _owner.Router;

    private CommandCatalog Commands => _owner.Commands;
}
