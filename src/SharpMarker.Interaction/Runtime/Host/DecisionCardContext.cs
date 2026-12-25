using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed class DecisionCardContext( AppState state, ICommandQueries runtime, ChromeLayout layout )
{
    private (CommandCatalog Commands, UiText Text, bool ShowBadges, string Hint)? _questionMarkHint;

    internal UiText UiText => runtime.UiText;

    internal Size2 Size => state.Viewport.Size;

    internal DecisionPosition Position => state.Config.Overlay.DecisionPosition;

    internal Rect2? ToolbarBounds => layout.ToolbarBounds;

    internal ITextLayoutEngine TextLayout => state.ShapeContext.TextLayout;

    internal string QuestionMarkHint
    {
        get
        {
            var commands = runtime.Commands;
            var text = UiText;
            var showBadges = state.Config.Daemon.ShowQuestionMarkNumbers;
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
