using Wayscriber.Domain;
using Wayscriber.Interaction.Capture;
using Wayscriber.Interaction.Input;
using Wayscriber.Interaction.Localization;
using Wayscriber.Interaction.Operations;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Interaction.Text;

namespace Wayscriber.Interaction.Runtime.Host;

/// <summary>
/// Copy text from screen, once the region picker has chosen its region. The App crops, recognizes and copies in one worker, so the text
/// never reaches this state.
/// </summary>
internal sealed partial class InteractionRuntime
{
    private Outcome CompleteTextRecognition( OperationCompletion<TextRecognized> completion, OperationId operation )
    {
        var text = !completion.TryGetValue( out var read ) ? completion.Describe( UiText ) :
            read.Characters == 0 ? UiText.RuntimeNotices.NoTextFound :
            UiText.RuntimeNotices.CopiedCharacters( read.Characters, read.Unreadable );

        State.Notices.Tell( text );
        var scan = State
            .Surfaces.Items.OfType<TextScanSurface>( )
            .FirstOrDefault( );

        scan?.Settle( text );
        FlashReadText( completion, operation, scan );

        return Outcome.Consumed;
    }

    /// <summary>
    /// Each tick: a faded result chip leaves, a scan whose recognition expired says so, and a picker whose freeze never came gives up
    /// rather than waiting on.
    /// </summary>
    private Outcome TickTextRecognition( )
    {
        foreach ( var scan in Scans( ) )
        {
            if ( scan.Expired )
            {
                State.Surfaces.Remove( scan.Id );
            }
            else if ( !scan.Settled && !State.Operations.IsBusy( OperationSlot.TextRecognition ) )
            {
                scan.Settle( UiText.RuntimeNotices.TextRecognitionTimedOut );
            }
        }

        return RegionPicking.Tick( );
    }

    /// <summary>The scans on the stack, copied, since a tick may remove them; a tick without one, as nearly every tick is, copies nothing.</summary>
    private TextScanSurface[] Scans( ) => State.Surfaces.Find<TextScanSurface>( ) is null ? [] : [.. State.Surfaces.Items.OfType<TextScanSurface>( )];
}
