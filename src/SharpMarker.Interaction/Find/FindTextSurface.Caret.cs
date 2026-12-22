using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using FontNames = SharpMarker.Domain.FontNames;

namespace SharpMarker.Interaction.Find;

internal sealed partial class FindTextSurface
{
    private void PlaceCaret( Point2 point, bool extend )
    {
        var layout = app.Panels.TextLayout.Layout( _query.Text, new( FontNames.Sans, InlineTextFieldVisual.FontSize ), null, app.UiText.Language );
        if ( layout.Lines.IsEmpty )
        {
            return;
        }

        var caretX = TextLineGeometry.CaretX( layout.Lines[0], _query.Caret, _query.CaretAlternative );
        var width = Field.Width - 2 * InlineTextFieldVisual.Padding;
        var x = point.X - Field.Left - InlineTextFieldVisual.Padding + MathF.Max( 0, caretX - width + InlineTextFieldVisual.CaretRoom );
        var (stop, alternative) = TextLineGeometry.HitTest( layout.Lines[0], x );
        _query.PlaceCaret( stop.Offset, extend, alternative );
    }
}
