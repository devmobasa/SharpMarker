using SharpMarker.Domain;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A widget rebuilt with the same id keeps what its box made only while each piece still shows the widget: a slider's track and readout
/// are made again when its unit, its ticks or a value past the end of its range change, though the knob stays where it was.
/// </summary>
public sealed class WidgetLayoutRetentionTests
{
    private const string Id = "slider";

    [Fact]
    public void ASliderWhoseUnitAloneChangesReadsTheNewUnit( )
    {
        var layout = new WidgetLayout( );
        var width = Readout( layout, new Slider( Id, DomainTokens.DrawingPropertyNames.Width, 10, 1, 50 ) );
        var rotation = Readout( layout, new Slider( Id, DomainTokens.DrawingPropertyNames.Rotation, 10, 1, 50 ) );

        Assert.Contains( "px", width.Readout );
        Assert.Contains( "°", rotation.Readout );
        Assert.Equal( width.Fraction, rotation.Fraction );
    }

    [Fact]
    public void ASliderWhoseTicksChangeShowsTheNewTicks( )
    {
        var layout = new WidgetLayout( );
        var ticked = Readout( layout, new Slider( Id, DomainTokens.DrawingPropertyNames.Width, 10, 1, 50, SliderCurve.Width ) );
        var plain = Readout( layout, new Slider( Id, DomainTokens.DrawingPropertyNames.Width, 10, 1, 50 ) );

        Assert.NotEmpty( ticked.Ticks );
        Assert.Empty( plain.Ticks );
    }

    [Fact]
    public void ASliderPastTheEndOfItsRangeReadsItsValue( )
    {
        var layout = new WidgetLayout( );
        var sixty = Readout( layout, new Slider( Id, DomainTokens.DrawingPropertyNames.Width, 60, 1, 50 ) );
        var seventy = Readout( layout, new Slider( Id, DomainTokens.DrawingPropertyNames.Width, 70, 1, 50 ) );

        Assert.Equal( sixty.Fraction, seventy.Fraction );
        Assert.Contains( "60", sixty.Readout );
        Assert.Contains( "70", seventy.Readout );
    }

    [Fact]
    public void AnUnchangedSliderKeepsItsVisualAndNode( )
    {
        var layout = new WidgetLayout( );
        var first = Node( layout, new Slider( Id, DomainTokens.DrawingPropertyNames.Width, 10, 1, 50 ) );
        var second = Node( layout, new Slider( Id, DomainTokens.DrawingPropertyNames.Width, 10, 1, 50 ) );

        Assert.Same( first, second );
        Assert.NotSame( second, Node( layout, new Slider( Id, DomainTokens.DrawingPropertyNames.Width, 10, 1, 50 ), NodeLayer.Overlay ) );
    }

    private static SliderVisual Readout( WidgetLayout layout, Slider slider ) =>
        Assert.IsType<WidgetVisual>( Node( layout, slider ).Payload ).Slider!;

    private static DisplayNode Node( WidgetLayout layout, Slider slider, NodeLayer layer = NodeLayer.Chrome )
    {
        layout.Arrange( slider, new( 0, 0, 200, 40 ) );
        var builder = new DisplayListBuilder( );
        layout.Build( builder, "test", layer, null, null, UiText.English );

        return Assert.Single( builder.Build( ), node => node.Key.Owner == "test:" + Id );
    }
}
