using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class DecisionCardSurface
{
    private const float MinimumDisclosureLineHeight = 22;

    private const float MinimumMarkHintLineHeight = 17;

    private const int FirstDisclosureLine = 2;

    private const string MarkHintLabel = ":mark-hint";

    private readonly record struct QuestionDetails( float Width, TextLayout Disclosure, TextLayout Hint )
    {
        internal float Height => DisclosureHeight( Disclosure ) + HintHeight( Hint );
    }

    private (float ViewportWidth, string Language, string Hint, QuestionDetails Details)? _questionDetails;

    internal static bool QuestionFits( DecisionCardContext app )
    {
        var inset = app.Position == DecisionPosition.TopCenter ? Inset : 0;
        var details = LayoutQuestionDetails( app, app.QuestionMarkHint );

        return Height + details.Height <= app.Size.Height - inset;
    }

    private static QuestionDetails LayoutQuestionDetails( DecisionCardContext app, string hint )
    {
        var language = app.UiText.Language;
        var natural = app.TextLayout.Layout( hint, DetailFont, null, language );
        var desired = MathF.Max( Width, MathF.Ceiling( natural.Size.Width ) + LabelRoom );
        var width = MathF.Min( desired, app.Size.Width - 2 * Inset );
        var textWidth = MathF.Max( 1, width - LabelRoom );

        var fitted = natural.Size.Width <= textWidth ? natural : app.TextLayout.Layout( hint, DetailFont, textWidth, language );
        var disclosure = app.TextLayout.Layout( app.UiText.Capture.QuestionOriginalPixels, DetailFont, textWidth, language );

        return new( width, disclosure, fitted );
    }

    private static float DetailLineHeight( TextLayout layout, float minimum ) =>
        MathF.Max( minimum, MathF.Ceiling( layout.Size.Height / Math.Max( 1, layout.Lines.Length ) ) );

    private static float DisclosureHeight( TextLayout layout ) => DetailLineHeight( layout, MinimumDisclosureLineHeight ) * layout.Lines.Length;

    private static float HintHeight( TextLayout layout ) => DetailLineHeight( layout, MinimumMarkHintLineHeight ) * layout.Lines.Length;

    private QuestionDetails QuestionText( )
    {
        var width = app.Size.Width;
        var language = app.UiText.Language;
        var hint = app.QuestionMarkHint;
        if ( _questionDetails is { } cached && cached.ViewportWidth == width && cached.Language == language && cached.Hint == hint )
        {
            return cached.Details;
        }

        var details = LayoutQuestionDetails( app, hint );
        _questionDetails = (width, language, hint, details);

        return details;
    }

    private Rect2 LayQuestionDetails( Rect2 bounds )
    {
        var details = QuestionText( );
        bounds = LayDetails( bounds, details.Disclosure, MinimumDisclosureLineHeight, FirstDisclosureLine );

        return LayDetails( bounds, details.Hint, MinimumMarkHintLineHeight, 0, Id.Value + MarkHintLabel );
    }

    private Rect2 LayDetails( Rect2 bounds, TextLayout layout, float minimumLineHeight, int firstLine, string? owner = null )
    {
        var lineHeight = DetailLineHeight( layout, minimumLineHeight );
        var top = MathF.Max( bounds.Top, bounds.Bottom - lineHeight * layout.Lines.Length );
        for ( var index = 0; index < layout.Lines.Length; index++ )
        {
            var y = top + index * lineHeight;
            var line = new Rect2( bounds.Left, y, bounds.Right, y + lineHeight );
            var label = layout.Lines[index].Text.TrimEnd( );

            LayLine( line, WidgetKind.NoticeDetail, label, firstLine + index, owner );
        }

        return new( bounds.Left, bounds.Top, bounds.Right, top );
    }
}
