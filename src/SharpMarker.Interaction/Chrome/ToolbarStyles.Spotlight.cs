using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;

namespace SharpMarker.Interaction.Chrome;

internal static partial class ToolbarStyles
{
    internal const string SpotlightProperty = "spotlight-magnification";

    private const string SpotlightRow = "spotlight-style";

    private const string HighlightRow = "highlight-style";

    private static Row Spotlight( IToolbarStylesContext app ) => PointerStyle( SpotlightRow,
        new Slider( SpotlightProperty, SpotlightProperty, app.SpotlightMagnification,
            SpotlightValues.MinimumMagnification, SpotlightValues.MaximumMagnification )
        {
            Label = app.UiText.ToolbarStyles.Magnification,
            Hint = app.CanMagnifySpotlight ? app.UiText.ToolbarStyles.MagnifyTheSpotlightOpening : app.UiText.ToolbarStyles.FreezeForPreview,
            ValueHint = app.UiText.ToolbarStyles.SpotlightMagnificationClickToTypeScrollToAdjust,
            Snap = SpotlightValues.MagnificationStep,
            WheelStep = SpotlightValues.MagnificationStep
        } );

    private static Row Highlight( IToolbarStylesContext app ) => PointerStyle( HighlightRow,
        new Slider( HighlightRingStyle.Property, HighlightRingStyle.Property, app.ClickRadius,
            ClickHighlightLimits.MinimumRadius, ClickHighlightLimits.MaximumRadius )
        {
            Label = app.UiText.ToolbarStyles.HighlightRingSize,
            Hint = app.UiText.ToolbarStyles.HighlightRingSize,
            ValueHint = app.UiText.ToolbarStyles.HighlightRingSizeClickToTypeScrollToAdjust,
            WheelStep = HighlightRingStyle.StepPixels
        } );

    private static Row PointerStyle( string id, Slider slider ) => new( id, [slider with { Compact = true, PreferredWidth = Slider.CompactWidth }] )
    {
        FitContent = true,
        Panel = true,
        Padding = Padding
    };
}
