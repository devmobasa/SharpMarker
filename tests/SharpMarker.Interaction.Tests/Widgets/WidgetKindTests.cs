using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Each painted widget names its painter's kind itself, as a constant, rather than by its record's type name, so renaming a record never
/// changes what Rendering paints and laying a widget down reads no type metadata.
/// </summary>
public sealed class WidgetKindTests
{
    public static TheoryData<Widget, string> Widgets => new( )
    {
        { new Button( "b", "c" ), "Button" },
        { new Toggle( "t", "c", true ), "Toggle" },
        { new Slider( "s", "width", 4, 1, 10 ), "Slider" },
        { new Swatch( "w", new Rgba( 1, 2, 3 ) ), "Swatch" },
        { new TextField( "f", "text" ), "TextField" },
        { new Separator( "p" ), "Separator" },
        { new Tooltip( "o", "tip" ), "Tooltip" },
        { new SectionHeader( "h" ), "SectionHeader" },
        { new Caption( "c" ), "Caption" },
        { new Caption( "m" ) { Muted = true }, "CaptionHint" },
        { new ColorField( "l", "c", null ), "ColorField" },
        { new Handle( "g" ), "Handle" }
    };

    [Theory]
    [MemberData( nameof( Widgets ) )]
    public void EachPaintedWidgetHasItsPaintersKind( Widget widget, string kind )
    {
        Assert.Equal( kind, widget.Kind );

        var layout = new WidgetLayout( );
        layout.Arrange( widget, new( 0, 0, 100, 40 ) );
        var builder = new DisplayListBuilder( );
        layout.Build( builder, "test", NodeLayer.Chrome, null, null, UiText.English );
        var node = Assert.Single( builder.Build( ), candidate => candidate.Key.Owner == "test:" + widget.Id );
        Assert.Equal( kind, Assert.IsType<WidgetVisual>( node.Payload ).Kind );
    }
}
