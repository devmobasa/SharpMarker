using System.Collections.Immutable;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>
/// The place settings drawn as miniature screens: the status bar's, the zoom pill's and the floating badge's corners, the input HUD's six
/// places, and the toolbar's draggable preview under its two position sliders. Every screen draws the other chrome from the draft, so it
/// follows edits on any row.
/// </summary>
internal static class PositionFields
{
    /// <summary>A place setting: the picker writes the chosen place's value, and shows the value and the draft after every edit.</summary>
    /// <param name="draft">The configuration the draft holds now, whose other chrome the picker draws.</param>
    internal static FieldParts Place( FieldContext context, ScreenChrome subject, ImmutableArray<PickerPlace> places, ConfiguratorText text,
        Func<AppConfig> draft )
    {
        string Caption( string? token ) => ChoiceCaptions.Caption( context.Key, token, text.Choices );

        var picker = new PositionPicker( context.Name, subject, places, Caption, text.Positions, token => context.Change( JsonValue.Create( token ) ) );
        picker.Show( Token( context.Value ), draft( ) );

        return new FieldParts( picker, picker, value => picker.Show( Token( value ), draft( ) ), value => Caption( Token( value ) ) );
    }

    /// <summary>Toolbar › vertical position: its slider, with the toolbar's preview below, which both position sliders and a drag move.</summary>
    /// <param name="move">A drag on the preview: both fractions in one edit, so the sliders and every screen follow at once.</param>
    internal static FieldParts VerticalPosition( FieldContext context, ConfiguratorText text, Func<AppConfig> draft, Action<float, float> move )
    {
        var slider = SliderFields.PercentPosition( context, text );
        var preview = new ToolbarPositionPreview( FieldNames.Of( context.Section, LocalNames.ToolbarPreview ), text.Positions, move );
        preview.Show( draft( ) );

        void Show( JsonNode? value )
        {
            slider.Show?.Invoke( value );
            preview.Show( draft( ) );
        }

        return slider with { Show = Show, Below = PreviewRow( preview, text ) };
    }

    private static string? Token( JsonNode? value ) => value?.GetValue<string>( );

    /// <summary>The preview as a row of the card, its name and help beside it, so it lines up with the sliders above.</summary>
    private static Border PreviewRow( ToolbarPositionPreview preview, ConfiguratorText text )
    {
        var labels = SettingsLayout.Labels( text.Positions.Preview, text.Positions.PreviewHelp );

        return SettingsLayout.Row( labels, SettingsLayout.Labelled( preview, text.Positions.Preview ) );
    }
}

file static class LocalNames
{
    /// <summary>The key the toolbar's preview is named by: no setting has it, as the preview sets both position keys.</summary>
    internal const string ToolbarPreview = "position";
}
