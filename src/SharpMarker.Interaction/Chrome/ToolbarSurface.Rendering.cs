using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Chrome;

internal sealed partial class ToolbarSurface
{
    /// <summary>Whether the pointer held the fade when the toolbar was last built.</summary>
    private bool _builtHeld = true;

    protected override bool SuppressTooltips => App.HoldHintsShown;

    /// <summary>Whether the pointer has reached or left the toolbar's bounds since it was built, as it does through a gap between islands.</summary>
    internal bool FadeHoldChanged( ) => Held != _builtHeld;

    public override long? NextDeadline( long now )
    {
        var fade = _fade.NextDeadline( now, App.DrawnAt, Held );
        var tooltip = base.NextDeadline( now );
        var layout = App.MotionReduced ? null : _layoutMotion?.Due;

        return Deadlines.Earlier( fade, Deadlines.Earlier( tooltip, layout ) );
    }

    /// <summary>While Spotlight dims the canvas, the toolbar dims too until the pointer comes to use it.</summary>
    public override void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        Refresh( );
        _builtHeld = Held;
        _opacity = _fade.Opacity( App.Clock.Timestamp, App.DrawnAt, _builtHeld );
        if ( !BuildLayoutMotion( builder, layout ) )
        {
            base.Build( builder, layout );
        }

        if ( App.PresentationMode == PresentationMode.Spotlight && !_pointerInside )
        {
            Layout.BuildVeils( builder, Id.Value, NodeLayer.Chrome, _opacity );
        }
    }
}
