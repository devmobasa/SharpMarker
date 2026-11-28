using System.Text.Json.Nodes;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>
/// Settings drawn as sliders with a caption: the spotlight's numbers, named stops such as smoothing, positions and the palette's size as
/// percentages, and the palette's row count.
/// </summary>
internal static class SliderFields
{
    private const double SpotlightOpacityStep = 0.01;

    private const double PercentScale = 100;

    internal static FieldParts SpotlightNumber( FieldContext context, ConfiguratorText text )
    {
        var range = context.Key switch
        {
            SpotlightSettingNames.Magnification => new SliderRange( SpotlightValues.MinimumMagnification, SpotlightValues.MaximumMagnification,
                SpotlightValues.MagnificationStep, SpotlightValues.MagnificationStep ),
            SpotlightSettingNames.DimOpacity => new SliderRange( SpotlightValues.MinimumDimOpacity, SpotlightValues.MaximumDimOpacity,
                SpotlightOpacityStep, SpotlightOpacityStep ),
            _ => new SliderRange( SpotlightValues.MinimumFeather, SpotlightValues.MaximumFeather, SpotlightOpacityStep, SpotlightOpacityStep )
        };

        string Caption( double value ) => text.Editor.AdjacentUnit( value, context.Unit );
        var field = new SliderField( context.Name, context.Label, range, Caption, value => context.Change( JsonValue.Create( ( float ) value ) ) );
        field.Show( ( double ) BasicFields.Parse( context.Value! ) );

        return new FieldParts( field, field.Slider, value => field.Show( ( double ) BasicFields.Parse( value! ) ),
            value => Caption( ( double ) BasicFields.Parse( value! ) ) );
    }

    internal static FieldParts Stops( FieldContext context, IReadOnlyList<string> names )
    {
        var last = names.Count - 1;
        var range = new SliderRange( 0, last, 1, 1 );
        string Caption( double value ) => names[( int ) Math.Clamp( Math.Round( value ), 0, last )];
        var field = new SliderField( context.Name, context.Label, range, Caption, value => context.Change( JsonValue.Create( ( int ) Math.Round( value ) ) ) );
        field.Show( ( double ) BasicFields.Parse( context.Value! ) );

        return new FieldParts( field, field.Slider, value => field.Show( ( double ) BasicFields.Parse( value! ) ),
            value => Caption( ( double ) BasicFields.Parse( value! ) ) );
    }

    /// <summary>A position kept as 0–1, drawn as a percentage of the output.</summary>
    internal static FieldParts PercentPosition( FieldContext context, ConfiguratorText text ) =>
        PercentSlider( context, new SliderRange( 0, PercentScale, 1, 10 ), text );

    /// <summary>The palette's size, kept as a scale and drawn as a percentage of its default.</summary>
    internal static FieldParts PaletteSize( FieldContext context, ConfiguratorText text )
    {
        var step = Percent( SizeSteps.Step );
        var range = new SliderRange( Percent( PaletteScaleLimits.Minimum ), Percent( PaletteScaleLimits.Maximum ), step, step );

        return PercentSlider( context, range, text );
    }

    internal static FieldParts PaletteRowCount( FieldContext context, ConfiguratorText text )
    {
        var range = new SliderRange( PaletteRowLimits.Minimum, PaletteRowLimits.Maximum, 1, 1 );

        string Caption( double value ) => text.Editor.AdjacentUnit( value, context.Unit );
        var field = new SliderField( context.Name, context.Label, range, Caption, value => context.Change( JsonValue.Create( ( int ) value ) ) );
        field.Show( ( double ) BasicFields.Parse( context.Value! ) );

        return new FieldParts( field, field.Slider, value => field.Show( ( double ) BasicFields.Parse( value! ) ),
            value => Caption( ( double ) BasicFields.Parse( value! ) ) );
    }

    private static FieldParts PercentSlider( FieldContext context, SliderRange range, ConfiguratorText text )
    {
        string Caption( double value ) => text.Editor.Percent( value );
        var field = new SliderField( context.Name, context.Label, range, Caption, value => context.Change( Fraction( value ) ) );
        field.Show( ( double ) BasicFields.Parse( context.Value! ) * PercentScale );

        return new FieldParts( field, field.Slider, value => field.Show( ( double ) BasicFields.Parse( value! ) * PercentScale ),
            value => Caption( ( double ) BasicFields.Parse( value! ) * PercentScale ) );
    }

    private static double Percent( float scale ) => Math.Round( scale * PercentScale );

    private static JsonNode Fraction( double percent ) => JsonValue.Create( ( float ) (Math.Round( percent ) / PercentScale) );
}
