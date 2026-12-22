using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Pickers;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Text;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// Owner-thread completion of the clipboard reads and writes the colour picker and the text being typed start. What they read goes to
/// the open picker, the text field that asked for it or the text; a clipboard the host could not use is told in the host's words.
/// </summary>
internal static class ClipboardCompletions
{
    internal static Outcome ColorPaste( AppState state, UiText uiText, OperationCompletion<string> completion )
    {
        var picker = state
            .Surfaces.Items.OfType<ColorPickerSurface>( )
            .FirstOrDefault( );

        if ( picker is not null && completion.TryGetValue( out var text ) && Rgba.TryParseHex( text, out var color ) )
        {
            return picker.SetColor( color );
        }

        state.Notices.Tell( completion.Failure?.Describe( uiText ) ?? uiText.RuntimeNotices.ClipboardHoldsNoColour );

        return Outcome.With( new ReleaseOperationResult( completion ) );
    }

    internal static Outcome TextPaste( AppState state, UiText uiText, TextEditing editing, OperationId operation, OperationCompletion<TextPaste> completion )
    {
        if ( completion.TryGetValue( out var paste ) && FieldPaste.Complete( state, paste ) is { } pasted )
        {
            return pasted;
        }

        if ( paste is not null && editing.Active is { } editor )
        {
            return editor.CompletePaste( operation, paste );
        }

        if ( completion.Failure is { } failure )
        {
            state.Notices.Tell( failure.Describe( uiText ) );
        }

        return Outcome.Consumed;
    }

    internal static Outcome TextCopy( AppState state, UiText uiText, TextEditing editing, OperationCompletion<TextCopied> completion )
    {
        if ( completion.TryGetValue( out var copied ) )
        {
            editing.Active?.CompleteCopy( copied );
        }

        state.Notices.Tell( completion.Failure?.Describe( uiText ) ?? uiText.RuntimeNotices.TextCopied );

        return Outcome.Consumed;
    }
}
