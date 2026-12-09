using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class DecisionCardSurface
{
    private const float MinimumDisclosureLineHeight = 22;

    private const int FirstDisclosureLine = 2;

    private (float Width, string Language, TextLayout Layout)? _disclosure;

    internal static bool QuestionFits( DecisionCardContext app )
    {
        var inset = app.Position == DecisionPosition.TopCenter ? Inset : 0;
        var disclosure = WrapDisclosure( app, DisclosureWidth( app.Size ) );

        return QuestionHeight( disclosure ) <= app.Size.Height - inset;
    }

    private static float DisclosureWidth( Size2 size ) => MathF.Max( 1, MathF.Min( Width, size.Width - 2 * Inset ) - LabelRoom );

    private static TextLayout WrapDisclosure( DecisionCardContext app, float width ) =>
        app.TextLayout.Layout( app.UiText.Capture.QuestionOriginalPixels, DetailFont, width, app.UiText.Language );

    private static float DisclosureLineHeight( TextLayout layout ) =>
        MathF.Max( MinimumDisclosureLineHeight, MathF.Ceiling( layout.Size.Height / Math.Max( 1, layout.Lines.Length ) ) );

    private static float DisclosureHeight( TextLayout layout ) => DisclosureLineHeight( layout ) * layout.Lines.Length;

    private static float QuestionHeight( TextLayout layout ) => Height + DisclosureHeight( layout );

    private TextLayout Disclosure( )
    {
        var width = DisclosureWidth( app.Size );
        var language = app.UiText.Language;
        if ( _disclosure is { } cached && cached.Width == width && cached.Language == language )
        {
            return cached.Layout;
        }

        var layout = WrapDisclosure( app, width );
        _disclosure = (width, language, layout);

        return layout;
    }

    private Rect2 LayDisclosure( Rect2 bounds )
    {
        var layout = Disclosure( );
        var lineHeight = DisclosureLineHeight( layout );
        var top = MathF.Max( bounds.Top, bounds.Bottom - DisclosureHeight( layout ) );
        for ( var index = 0; index < layout.Lines.Length; index++ )
        {
            var y = top + index * lineHeight;
            var line = new Rect2( bounds.Left, y, bounds.Right, y + lineHeight );
            LayLine( line, WidgetKinds.NoticeDetail, layout.Lines[index].Text, FirstDisclosureLine + index );
        }

        return new( bounds.Left, bounds.Top, bounds.Right, top );
    }
}
