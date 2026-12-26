using System.Collections.Immutable;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction.Input;
using Wayscriber.Interaction.Runtime.Host;

namespace Wayscriber.Interaction.Commands;

internal sealed partial class CanvasCommands
{
    private readonly InteractionRuntime _owner;

    internal CanvasCommands( InteractionRuntime owner ) => _owner = owner;

    private AppState State => _owner.State;

    private InputRouter Router => _owner.Router;

    private CommandCatalog Commands => _owner.Commands;

    private ChromeCommands Chrome => _owner.Chrome;
}
