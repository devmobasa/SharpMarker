using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed class DecisionCardContext( InteractionRuntime owner )
{
    internal UiText UiText => owner.UiText;

    internal Size2 Size => owner.State.Viewport.Size;

    internal DecisionPosition Position => owner.State.Config.Overlay.DecisionPosition;

    internal Rect2? ToolbarBounds => owner.ChromeLayout.ToolbarBounds;

    internal ITextLayoutEngine TextLayout => owner.State.ShapeContext.TextLayout;
}
