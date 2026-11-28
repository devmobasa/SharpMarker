using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class PanelContext
{
    public ActivityHistory Activity => _owner.State.Operations.History;

    public Outcome RunActivityAction( ActivityEntry entry, int button )
    {
        var action = button == 0 ? entry.First : entry.Second;
        if ( action is not null )
        {
            return action.Run( );
        }

        return entry is { State: ActivityState.Failed, RetryCommand: { } command } ? Execute( command ) : Outcome.Consumed;
    }
}
