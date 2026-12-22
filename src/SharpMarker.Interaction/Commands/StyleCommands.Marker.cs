using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class StyleCommands
{
    /// <summary>
    /// Wayscriber's marker opacity keys: the highlighter's opacity for its next strokes, whichever tool is chosen, in 5% steps from 5% to
    /// 90%. An opacity already outside that range, set from its slider, is never pushed the wrong way.
    /// </summary>
    private Outcome StepMarkerOpacity( bool raise )
    {
        var tools = State.Session.Tools;
        var style = tools.StyleFor( Tool.Highlighter );
        var opacity = raise ? Raised( style.Opacity ) : Lowered( style.Opacity );
        if ( opacity != style.Opacity )
        {
            var value = new PropertyValue.Number( opacity );
            var changed = ToolDefaults.WithProperty( tools, DrawingPropertyNames.Opacity, value, Tool.Highlighter ) ?? tools;
            _owner.Publisher.Publish( State.Session with { Tools = changed } );
        }

        State.Notices.Tell( _owner.UiText.StyleNotices.HighlighterOpacity( ( int ) MathF.Round( opacity * 100 ) ) );

        return Outcome.Consumed;
    }

    private static float Raised( float opacity ) =>
        opacity >= MaximumMarkerOpacity ? opacity : Stepped( MathF.Min( opacity + MarkerOpacityStep, MaximumMarkerOpacity ) );

    private static float Lowered( float opacity ) =>
        opacity <= MinimumMarkerOpacity ? opacity : Stepped( MathF.Max( opacity - MarkerOpacityStep, MinimumMarkerOpacity ) );

    /// <summary>Two decimals, so repeated steps land on 0.40 and not 0.39999998.</summary>
    private static float Stepped( float opacity ) => MathF.Round( opacity, 2 );

    private const float MarkerOpacityStep = 0.05f;

    private const float MinimumMarkerOpacity = DrawingDefaultLimits.MinimumHighlighterOpacity;

    private const float MaximumMarkerOpacity = DrawingDefaultLimits.MaximumHighlighterOpacity;
}
