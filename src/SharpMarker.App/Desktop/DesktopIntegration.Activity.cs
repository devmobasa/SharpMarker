using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services.Processes;

namespace SharpMarker.App;

internal sealed partial class DesktopIntegration
{
    /// <summary>
    /// Work that may finish while the overlay is hidden, as the operation table says, tells its result in a desktop notification titled with
    /// it. The update check has a notification of its own.
    /// </summary>
    internal void NotifyHiddenActivity( OperationId operation, OperationCompletion completion )
    {
        if ( _host.Overlay is not null || !_controller.State.Operations.TrySlot( operation, out var slot ) ||
             slot == OperationSlot.UpdateCheck || !OperationSpecs.For( slot ).FinishesHidden )
        {
            return;
        }

        var message = completion.Describe( _controller.UiText );
        if ( completion is OperationCompletion<OperationMessage> delivered && delivered.TryGetValue( out var result ) )
        {
            message = result.Describe( _controller.UiText );
        }

        if ( completion is OperationCompletion<TextRecognized> recognized && recognized.TryGetValue( out var read ) )
        {
            if ( read.Characters == 0 )
            {
                message = _controller.UiText.RuntimeNotices.NoTextFound;
            }
            else
            {
                message = _controller.UiText.RuntimeNotices.CopiedCharacters( read.Characters, read.Unreadable );
            }
        }

        var text = _controller.UiText.Activity;
        if ( message.Length == 0 )
        {
            message = text.State( ActivityState.Done );
        }

        _ = Notifications.SendAsync( ActivityTitle( operation, slot ), message );
    }

    private string ActivityTitle( OperationId operation, OperationSlot slot )
    {
        var history = _controller.State.Operations.History;
        for ( var index = 0; index < history.Count; index++ )
        {
            if ( history[index].Id == operation )
            {
                return history[index].Name;
            }
        }

        return _controller.UiText.Activity.Name( slot );
    }
}
