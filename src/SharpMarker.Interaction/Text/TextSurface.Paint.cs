using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Text;

internal sealed partial class TextSurface
{
    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var draft = PaintSnapshot;
        var data = TextEditorLayout.TextKindData( draft, State.ShapeContext );
        var caret = CaretGeometry( );

        // A dashed frame shows the text being edited and how far it reaches, up to the wrap handle beside it.
        var frame = new Rect2( -4, -4, MathF.Max( 40, data.Layout.Size.Width ) + CardPadding( data.Style ) + 6, data.Layout.Size.Height + 4 );
        builder.Add( new( new( NodeLayer.Live, LocalNames.TextFrame, 0 ), data.Transform.Transform( frame ), NodeSpace.World,
            new TextFrameVisual( data.Transform, frame ) ) );

        var width = MathF.Max( 1.5f, data.Style.Size * .06f );
        var box = new Rect2( caret.Position.X - width / 2 - 1, caret.Position.Y - 1, caret.Position.X + width / 2 + 1, caret.Position.Y + caret.Height + 1 );
        builder.Add( new( new( NodeLayer.Live, LocalNames.TextCaret, 0 ), data.Transform.Transform( box ), NodeSpace.World,
            new TextCaretVisual( data.Transform, caret.Position, caret.Height, _caret && _preeditCaret >= 0, "", data.Style,
                draft.Style ) ) );

        if ( _editor.Selected && _preedit.Length == 0 )
        {
            var rectangles = _editor.SelectionRanges
                .SelectMany( range => TextLineGeometry.Selection( data.Layout, range.Start, range.End ) )
                .ToImmutableArray( );
            builder.Add( new( new( NodeLayer.Live, LocalNames.TextSelection, 0 ), State.Kinds.WorldBounds( draft, State.ShapeContext ), NodeSpace.World,
                new TextSelectionVisual( data.Transform, rectangles, false ) ) );
        }

        if ( _preedit.Length > 0 )
        {
            var rectangles = TextLineGeometry.Selection( data.Layout, _editor.Start, _editor.Start + _preedit.Length );
            builder.Add( new( new( NodeLayer.Live, LocalNames.TextPreedit, 0 ), State.Kinds.WorldBounds( draft, State.ShapeContext ), NodeSpace.World,
                new TextSelectionVisual( data.Transform, rectangles, true ) ) );
        }

        builder.Add( new( new( NodeLayer.Chrome, LocalNames.TextWrap, 0 ), WrapBounds, NodeSpace.Screen,
            new WidgetVisual( WidgetKinds.WrapHandle, _app.UiText.Feedback.WrapWidth ) ) );
    }
}

file static class LocalNames
{
    internal const string TextCaret = "text-caret";

    internal const string TextFrame = "text-frame";

    internal const string TextPreedit = "text-preedit";

    internal const string TextSelection = "text-selection";

    internal const string TextWrap = "text-wrap";
}
