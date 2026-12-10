using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using FontNames = SharpMarker.Domain.FontNames;

namespace SharpMarker.Interaction.Find;

internal sealed partial class FindTextSurface
{
    private void PlaceCaret( Point2 point, bool extend )
    {
        var layout = app.Panels.TextLayout.Layout( _editor.Text, new( FontNames.Sans, InlineTextFieldVisual.FontSize ), null, app.UiText.Language );
        if ( layout.Lines.IsEmpty )
        {
            return;
        }

        var caretX = TextLineGeometry.CaretX( layout.Lines[0], _editor.Caret, _editor.VisualHint?.Alternative );
        var width = Field.Width - 2 * InlineTextFieldVisual.Padding;
        var x = point.X - Field.Left - InlineTextFieldVisual.Padding + MathF.Max( 0, caretX - width + InlineTextFieldVisual.CaretRoom );
        var (stop, alternative) = TextLineGeometry.HitTest( layout.Lines[0], x );
        _editor.Move( stop.Offset, extend );
        _editor.VisualHint = new( 0, alternative );
    }
}
