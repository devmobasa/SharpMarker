using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction.Input;
using Wayscriber.Interaction.Runtime.Host;

namespace Wayscriber.Interaction.Commands;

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
