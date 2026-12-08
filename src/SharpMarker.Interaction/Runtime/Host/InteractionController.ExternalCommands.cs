using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Interaction.Runtime.Host;

public sealed partial class InteractionController
{
    public string? ExternalCommandRefusal( string name ) => new ExternalCommands( _runtime ).Refusal( name );

    public ExternalCommandResult ExecuteExternalCommand( CommandDef command, string? argument, ExternalCommandOrigin origin ) =>
        new ExternalCommands( _runtime ).Execute( command, argument, origin );

    public bool TryTrackRegionScreenshot( string command, Action<OperationId?, string?> finished ) =>
        _runtime.RegionPicking.TryTrackScreenshot( command, finished );
}
