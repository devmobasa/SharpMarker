using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Interaction.Chrome;

internal static partial class ToolbarStyles
{
    private static void AddRedactionControls(
        List<Widget> items, Shape? primary, ImmutableArray<PropertySpec>? fields, ToolSettings tools, IToolbarStylesContext app )
    {
        var mode = fields?.FirstOrDefault( field => field.Id.Value == DomainTokens.DrawingPropertyNames.RedactionMode )
            ?.Value as PropertyValue.Choice;

        if ( mode is null && (primary is not null || tools.CurrentTool != Tool.Redaction) )
        {
            return;
        }

        items.Clear( );
        var defaults = tools.Redaction;
        var chosen = mode?.Value ?? DrawingChoices.RedactionModeValue( defaults.Mode );
        foreach ( var (id, label, value, full) in new[]
                 {
                     ("secure", app.UiText.ToolbarStyles.Secure, DrawingChoices.Values.Secure, app.UiText.ToolbarStyles.Secure),
                     ("blackout", app.UiText.ToolbarStyles.Black, DrawingChoices.Values.BlackOut, app.UiText.ToolbarStyles.BlackOut),
                     ("blur", app.UiText.ToolbarStyles.Blur, DrawingChoices.Values.Blur, app.UiText.ToolbarStyles.BlurVisualOnly),
                     ("pixelate", app.UiText.ToolbarStyles.Pixelate, DrawingChoices.Values.Pixelate, app.UiText.ToolbarStyles.PixelateVisualOnly)
                 } )
        {
            items.Add( new Toggle( LocalNames.Redaction + id, LocalNames.WidgetCommandsRedaction + id, chosen == value )
            {
                Look = WidgetLook.Segment,
                Label = label,
                PreferredWidth = 72,
                Hint = app.UiText.ToolbarStyles.VisualRedactionHint( full )
            } );
        }

        var area = (fields?.FirstOrDefault( field => field.Id.Value == DomainTokens.DrawingPropertyNames.RedactionArea )
                       ?.Value as PropertyValue.Choice)?.Value ??
                   DrawingChoices.RedactionAreaValue( defaults.Area );

        items.Add( new Spacer( LocalNames.RedactionAreaGap ) { PreferredWidth = 8 } );
        items.Add( new Toggle( LocalNames.RedactionRectangle, CommandNames.RedactionRectangle, area == DrawingChoices.Values.Rectangle )
        {
            Look = WidgetLook.Segment,
            Label = app.UiText.ToolbarStyles.Rect,
            Hint = app.UiText.ToolbarStyles.RectangleArea,
            PreferredWidth = 60
        } );

        items.Add( new Toggle( LocalNames.RedactionEllipse, CommandNames.RedactionEllipse, area == DrawingChoices.Values.Ellipse )
        {
            Look = WidgetLook.Segment,
            Label = app.UiText.ToolbarStyles.Ellipse,
            Hint = app.UiText.ToolbarStyles.EllipseArea,
            PreferredWidth = 68
        } );

        items.Add( new Spacer( LocalNames.RedactionStrengthGap ) { PreferredWidth = 8 } );
        var strength = (fields?.FirstOrDefault( field => field.Id.Value == DomainTokens.DrawingPropertyNames.Strength )
                           ?.Value as PropertyValue.Number)?.Value ??
                       defaults.Strength;

        items.Add( new Slider( LocalNames.Strength, LocalNames.Strength, strength, 1, 50 )
        {
            Label = app.UiText.ToolbarStyles.Strength,
            PreferredWidth = 132,
            Snap = 1,
            WheelStep = 1
        } );
    }
}

file static class LocalNames
{
    internal const string Redaction = "redaction-";

    internal const string RedactionAreaGap = "redaction-area-gap";

    internal const string RedactionEllipse = "redaction-ellipse";

    internal const string RedactionRectangle = "redaction-rectangle";

    internal const string RedactionStrengthGap = "redaction-strength-gap";

    internal const string Strength = "strength";

    internal const string WidgetCommandsRedaction = "redaction_";
}
