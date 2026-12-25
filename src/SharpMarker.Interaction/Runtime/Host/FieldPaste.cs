using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Text;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>Pastes into the single-line fields with the clipboard read that the text being typed on the canvas uses.</summary>
internal static class FieldPaste
{
    /// <summary>Asks for the clipboard's text when the key pastes into a field; null for any other input.</summary>
    internal static Outcome? Ask( AppState state, InputRouter router, OperationText text, InputEvent input )
    {
        if ( input is not KeyEvent key || !FieldInput.IsPaste( key ) || TypedField( router, key ) is not { } field )
        {
            return null;
        }

        if ( key.Repeat || field.IsComposing )
        {
            return Outcome.Consumed;
        }

        var admission = state.Operations.Admit( OperationSlot.TextPaste, text );

        return admission.Accepted ? Outcome.With( new ReadTextClipboard( admission.Id, field.Id, field.Version ) ) : Outcome.Consumed;
    }

    /// <summary>
    /// Hands the text to the field that asked for it, unless the field has changed since. Null when no open field asked for it.
    /// </summary>
    internal static Outcome? Complete( AppState state, TextPaste paste )
    {
        foreach ( var surface in state.Surfaces.Items )
        {
            if ( surface is ITextFieldSurface { TextField: { } field } && field.Id == paste.Generation )
            {
                return field.Version == paste.Revision
                    ? surface.Handle( new TextCommit( state.Clock.Timestamp, paste.Text, 0, 0 ) )
                    : Outcome.Consumed;
            }
        }

        return null;
    }

    /// <summary>The field that both text and this key go to.</summary>
    private static SingleLineField? TypedField( InputRouter router, KeyEvent key )
    {
        if ( router.TextOwner( ) is not { } surface || router.ResolveKeyOwner( key ).Surface != surface.Id )
        {
            return null;
        }

        return (surface as ITextFieldSurface)?.TextField;
    }
}
