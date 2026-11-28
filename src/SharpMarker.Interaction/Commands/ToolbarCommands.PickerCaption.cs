using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class ToolbarCommands
{
    private Func<PickerText, string> PickerCaption( string property )
    {
        var count = Math.Max( 1, State.Selection.Length );
        if ( property == TokenNames.Fill )
        {
            return text => text.FillColor( count );
        }

        if ( property == TokenNames.Background )
        {
            return static text => text.NoteColor;
        }

        if ( IsTextColorTarget( ) )
        {
            return static text => text.TextColor;
        }

        return State.Selection.IsEmpty ? static text => text.PenColor : text => text.OutlineColor( count );
    }

    private bool IsTextColorTarget( )
    {
        if ( _owner.Text.Active is not null || State.Session.Tools.CurrentTool == Tool.Text )
        {
            return true;
        }

        return State.PrimaryShape is { } shape && State.Kinds.For( shape ).Capabilities.HasFlag( ShapeCapabilities.Text );
    }
}
