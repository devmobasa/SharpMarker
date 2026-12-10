using System.Text.Json.Nodes;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator;

/// <summary>A small drawing sample inside the group that edits its style.</summary>
internal static class DrawingSampleField
{
    private const string SampleSuffix = "_sample";

    private const string SliderSuffix = "_adjust";

    private const double SampleHeight = 84;

    private const double ThicknessStep = 1;

    private const double ThicknessPage = 5;

    internal static FieldParts Attach( FieldContext context, FieldParts parts, Func<AppConfig> draft, ConfiguratorText text,
        Func<StylePreviewRenderer> renderer, List<StylePreviewImage> lifetime )
    {
        if ( context.Section != SettingsCatalogNames.Drawing || SampleTool( context.Key ) is not { } tool )
        {
            return parts;
        }

        var image = new StylePreviewImage( context.Name + SampleSuffix, ( width, height, scale ) =>
            renderer( ).RenderDrawingSample( draft( ), tool, width, height, scale, text.Previews ), _ => { } )
        { Height = SampleHeight };
        AutomationProperties.SetName( image, text.Previews.Title );
        image.Show( StylePreviewRenderer.DrawingSampleKey( draft( ), tool ) );
        lifetime.Add( image );
        if ( context.Key == FieldKeys.Thickness && parts.Primary is NumericUpDown number )
        {
            return WithThicknessSlider( context, parts, draft, text, image, number );
        }

        return parts with { Show = Show, Below = image };

        void Show( JsonNode? value )
        {
            if ( parts.Primary is NumericUpDown size )
            {
                size.Value = BasicFields.Parse( value! );
            }
            else
            {
                parts.Show?.Invoke( value );
            }

            image.Show( StylePreviewRenderer.DrawingSampleKey( draft( ), tool ) );
        }
    }

    private static FieldParts WithThicknessSlider( FieldContext context, FieldParts parts, Func<AppConfig> draft, ConfiguratorText text,
        StylePreviewImage image, NumericUpDown number )
    {
        var slider = new SliderField( context.Name + SliderSuffix, context.Label, ThicknessRange( draft( ).Drawing ),
            value => text.Editor.AdjacentUnit( value, context.Unit ), value => context.Change( JsonValue.Create( ( float ) value ) ) )
        { HorizontalAlignment = HorizontalAlignment.Right };
        var content = new StackPanel { Spacing = CompanionTheme.Unit, Children = { slider, image } };

        void Show( JsonNode? value )
        {
            var config = draft( );
            var drawing = config.Drawing;
            slider.Configure( ThicknessRange( drawing ) );
            slider.Show( drawing.DefaultThickness );
            number.Value = ( decimal ) drawing.DefaultThickness;
            image.Show( StylePreviewRenderer.DrawingSampleKey( config, Tool.Pen ) );
        }

        Show( context.Value );

        return parts with { Show = Show, Below = content };
    }

    private static SliderRange ThicknessRange( DrawingConfig drawing ) => new( drawing.MinThickness, drawing.MaxThickness, ThicknessStep, ThicknessPage );

    private static Tool? SampleTool( string key ) => key switch
    {
        FieldKeys.Thickness or FieldKeys.SmoothingPasses => Tool.Pen,
        SettingNames.FontSize => Tool.Text,
        _ => null
    };

    private static class FieldKeys
    {
        internal const string Thickness = "defaultThickness";

        internal const string SmoothingPasses = "smoothingPasses";

    }
}
