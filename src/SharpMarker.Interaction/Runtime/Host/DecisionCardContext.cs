using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed class DecisionCardContext( InteractionRuntime owner )
{
    private (CommandCatalog Commands, UiText Text, bool ShowBadges, string Hint)? _questionMarkHint;

    internal UiText UiText => owner.UiText;

    internal Size2 Size => owner.State.Viewport.Size;

    internal DecisionPosition Position => owner.State.Config.Overlay.DecisionPosition;

    internal Rect2? ToolbarBounds => owner.ChromeLayout.ToolbarBounds;

    internal ITextLayoutEngine TextLayout => owner.State.ShapeContext.TextLayout;

    internal string QuestionMarkHint
    {
        get
        {
            var commands = owner.Commands;
            var text = UiText;
            var showBadges = owner.State.Config.Daemon.ShowQuestionMarkNumbers;
            if ( _questionMarkHint is { } cached && cached.Commands == commands && cached.Text == text && cached.ShowBadges == showBadges )
            {
                return cached.Hint;
            }

            var bindings = commands.Bindings( new( CommandIds.InputQuestionMarkNote ) );
            var key = bindings.IsEmpty ? null : bindings[0].Display;
            var hint = text.Capture.QuestionMarkHint( showBadges, key );
            _questionMarkHint = (commands, text, showBadges, hint);

            return hint;
        }
    }
}
