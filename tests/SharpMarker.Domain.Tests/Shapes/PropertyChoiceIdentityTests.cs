using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

public sealed class PropertyChoiceIdentityTests
{
    [Theory]
    [InlineData( "BlackOut", RedactionMode.BlackOut )]
    [InlineData( "Blur", RedactionMode.Blur )]
    [InlineData( "Pixelate", RedactionMode.Pixelate )]
    public void RedactionChoicesUseStableValuesWithIndependentCaptions( string value, RedactionMode mode )
    {
        var option = DrawingChoices.RedactionModes.Single( choice => choice.Value == value ) with { Caption = "Secure" };
        var changed = new RedactionDefaults( ).WithProperty( "redactionMode", new PropertyValue.Choice( option.Value ) );

        Assert.Equal( mode, changed!.Mode );
        Assert.Null( new RedactionDefaults( ).WithProperty( "redactionMode", new PropertyValue.Choice( "Blur · visual only" ) ) );
        Assert.Null( new RedactionDefaults( ).WithProperty( "redactionMode", new PropertyValue.Choice( "Black out" ) ) );
    }

    [Fact]
    public void ShapePropertiesAdvertiseValuesThatRoundTripWithoutParsingCaptions( )
    {
        var shape = new RedactionShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = Session.Create( ).Tools.StyleFor( Tool.Redaction ),
            Area = new( RedactionAreaKind.Rectangle, new( 100, 50 ) ),
            Mode = RedactionMode.Secure,
            Strength = 12
        };

        var kind = new RedactionKind( );
        var field = kind.Properties( shape ).Fields.Single( field => field.Id.Value == "redactionMode" );
        var blur = field.Choices.Single( choice => choice.Value == "Blur" );
        var context = new ShapeContext( new TestTextLayout( ), _ => null );
        var changed = Assert.IsType<RedactionShape>( kind.SetProperty( shape, field.Id, new PropertyValue.Choice( blur.Value ), context ) );

        Assert.Equal( "Blur · visual only", blur.Caption );
        Assert.Equal( RedactionMode.Blur, changed.Mode );
        Assert.Same( shape, kind.SetProperty( shape, field.Id, new PropertyValue.Choice( blur.Caption ), context ) );
    }

    [Fact]
    public void ToolAndShapeCaptionsHaveExplicitEnglishSpellings( )
    {
        Assert.Equal( "Shape Pen", ToolCaptions.Name( Tool.ShapePen ) );
        Assert.Equal( "Click Highlights", ToolCaptions.Name( Tool.ClickHighlights ) );
        var shape = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = Session.Create( ).Tools.StyleFor( Tool.Rectangle ),
            Size = new( 10, 10 )
        };

        Assert.Equal( "rectangle", new RectangleKind( ).TypeName );
        Assert.Equal( "Rectangle", new RectangleKind( ).DisplayName( shape ) );
    }
}
