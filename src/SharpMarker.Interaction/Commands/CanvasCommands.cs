using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class CanvasCommands
{
    private readonly InteractionRuntime _owner;

    internal CanvasCommands( InteractionRuntime owner ) => _owner = owner;

    private AppState State => _owner.State;

    private InputRouter Router => _owner.Router;

    private CommandCatalog Commands => _owner.Commands;

    private ChromeCommands Chrome => _owner.Chrome;
}
