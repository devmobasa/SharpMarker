using SharpMarker.Config;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class ChromeCommands
{
    private bool? _spotlightAvailable;

    internal Outcome AdjustSpotlight( float steps )
    {
        State.SpotlightMagnification = SpotlightValues.StepMagnification( State.SpotlightMagnification, steps );
        State.Notices.Tell( _owner.UiText.ChromeNotices.Spotlight( State.SpotlightMagnification ) );
        SpotlightFeedback( action: true );

        return Outcome.Consumed;
    }

    /// <summary>Only an availability change or an explicit adjustment warns; suppressed presentation never consumes a warning.</summary>
    internal void SpotlightFeedback( bool action = false )
    {
        if ( _owner.Canvas.Presentation.Mode != PresentationMode.Spotlight || State.SpotlightMagnification <= SpotlightValues.MinimumMagnification )
        {
            _spotlightAvailable = null;

            return;
        }

        if ( _owner.CanvasView.HidePresentation || _owner.Passthrough.PassingThrough )
        {
            return;
        }

        var available = State.CanMagnifySpotlight;
        if ( !available && (action || _spotlightAvailable != available) )
        {
            State.Notices.Tell( _owner.UiText.ChromeNotices.FreezeTheScreenToPreviewSpotlightMagnification );
        }

        _spotlightAvailable = available;
    }
}
