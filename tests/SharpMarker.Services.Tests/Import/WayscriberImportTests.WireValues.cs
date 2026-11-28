using System.Collections.Immutable;
using System.Text;
using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Rendering;
using SharpMarker.Services.Import;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

public sealed partial class WayscriberImportTests
{
    // ArrowStyle and BlurStyle in Wayscriber draw/shape/types.rs use serde rename_all="kebab-case".
    [Theory]
    [InlineData( "standard", true, ArrowStyle.Standard, ArrowHeads.End )]
    [InlineData( "standard", false, ArrowStyle.Standard, ArrowHeads.Start )]
    [InlineData( "pointy", true, ArrowStyle.Pointy, ArrowHeads.End )]
    [InlineData( "pointy", false, ArrowStyle.Pointy, ArrowHeads.Start )]
    [InlineData( "curved", true, ArrowStyle.Curved, ArrowHeads.End )]
    [InlineData( "curved", false, ArrowStyle.Curved, ArrowHeads.Start )]
    [InlineData( "double", true, ArrowStyle.Standard, ArrowHeads.Both )]
    [InlineData( "double", false, ArrowStyle.Standard, ArrowHeads.Both )]
    public void ImportsEverySerializedArrowStyleAndHead( string token, bool head, ArrowStyle style, ArrowHeads heads )
    {
        var shape = JsonNode.Parse( """{"x1":20,"y1":30,"x2":120,"y2":80,"thick":2,"arrow_length":20,"arrow_angle":26,"bend":0.25}""" )!;
        shape["style"] = token;
        shape["head_at_end"] = head;
        var imported = ReadReleaseShape( "Arrow", shape );
        var arrow = Assert.Single( imported.Session.Document.Scenes.SelectMany( page => page.Shapes ).OfType<ArrowShape>( ) );

        Assert.Empty( imported.Entries.Where( entry => entry.Disposition == ImportDisposition.Invalid ) );
        Assert.Equal( style, arrow.ArrowStyle );
        Assert.Equal( heads, arrow.Heads );
    }

    [Theory]
    [InlineData( 0.25f, 35, 85 )]
    [InlineData( -0.25f, 85, 35 )]
    public void ArrowCurveMidpointKeepsWayscribersSelectedHeadConvention( float bend, float endHeadY, float startHeadY )
    {
        (string Style, bool? HeadAtEnd, ArrowHeads Heads, float CurveY)[] cases =
        [
            ("curved", true, ArrowHeads.End, endHeadY),
            ("curved", false, ArrowHeads.Start, startHeadY),
            ("curved", null, ArrowHeads.End, endHeadY),
            ("double", true, ArrowHeads.Both, endHeadY),
            ("double", false, ArrowHeads.Both, startHeadY),
            ("double", null, ArrowHeads.Both, endHeadY)
        ];

        foreach ( var (style, headAtEnd, heads, expectedY) in cases )
        {
            var value = JsonNode.Parse( """{"x1":20,"y1":60,"x2":220,"y2":60,"thick":2,"arrow_length":20,"arrow_angle":26}""" )!;
            value["style"] = style;
            value["bend"] = bend;
            if ( headAtEnd is { } atEnd )
            {
                value["head_at_end"] = atEnd;
            }

            var imported = ReadReleaseShape( "Arrow", value );
            var arrows = imported.Session.Document.Scenes
                .SelectMany( page => page.Shapes )
                .OfType<ArrowShape>( );

            var arrow = Assert.Single( arrows );

            Assert.Equal( heads, arrow.Heads );
            Assert.Equal( new Point2( 20, 60 ), arrow.Start );
            Assert.Equal( new Point2( 220, 60 ), arrow.End );

            // Double is straight, but its retained bend must still describe the same curve after cycling the style.
            var curved = arrow with { ArrowStyle = ArrowStyle.Curved };

            Assert.Equal( new Point2( 120, expectedY ), ArrowCurveGeometry.Point( curved, 0.5f ) );
            if ( heads == ArrowHeads.Both )
            {
                var shaft = ArrowHeadGeometry.Shaft( arrow );

                Assert.False( shaft.Curved );
                Assert.Equal( new Point2( 120, 60 ), shaft.Control );
            }
        }
    }

    [Theory]
    [InlineData( "gaussian", RedactionMode.Blur )]
    [InlineData( "pixelate", RedactionMode.Pixelate )]
    [InlineData( "secure", RedactionMode.Secure )]
    [InlineData( "black-out", RedactionMode.BlackOut )]
    public void ImportsEverySerializedRedactionStyle( string token, RedactionMode mode )
    {
        var shape = JsonNode.Parse( """{"x":20,"y":30,"w":120,"h":80,"strength":12}""" )!;
        shape["style"] = token;
        var imported = ReadReleaseShape( "BlurRect", shape );
        var redaction = Assert.Single( imported.Session.Document.Scenes.SelectMany( page => page.Shapes ).OfType<RedactionShape>( ) );

        Assert.Empty( imported.Entries.Where( entry => entry.Disposition == ImportDisposition.Invalid ) );
        Assert.Equal( mode, redaction.Mode );
    }

    [Fact]
    public void SavedFontWeightsUseWayscribersPangoNamesAndNumericRounding( )
    {
        (string Source, int Expected)[] weights =
        [
            ("700", 700),
            ("750", 800),
            ("light", 300),
            ("ultralight", 200),
            ("normal", 400),
            ("bold", 700),
            ("heavy", 900),
            ("ultrabold", 800),
            ("semilight", 350),
            ("book", 380),
            ("medium", 500),
            ("semibold", 600),
            ("thin", 100),
            ("ultraheavy", 900),
            ("1000", 900),
            ("0", 100)
        ];

        foreach ( var (weight, expected) in weights )
        {
            var text = TextValue( );
            text["font_descriptor"]!["weight"] = weight;
            var imported = ReadReleaseShape( "Text", text );
            var shape = Assert.Single( imported.Session.Document.Scenes.SelectMany( page => page.Shapes ).OfType<TextShape>( ) );

            Assert.Equal( expected, shape.TextStyle.Weight );
        }
    }

    [Theory]
    [InlineData( 255, 178 )]
    [InlineData( 0, 77 )]
    public void TextBackgroundRendersWayscriberContrastAtThirtyPercent( byte ground, byte blended )
    {
        var value = TextValue( );
        value["background_enabled"] = true;
        value["color"] = JsonNode.Parse( """{"r":1,"g":0,"b":0,"a":1}""" );
        var imported = ReadReleaseShape( "Text", value, ground );
        var shape = Assert.Single( imported.Session.Document.Scenes.SelectMany( page => page.Shapes ).OfType<TextShape>( ) );
        using var text = new SkiaTextLayoutEngine( );
        using var composer = new FrameComposer( text, colors: ( ) => InkColors.AsDrawn );
        using var pixels = new SKBitmap( 400, 200, SKColorType.Rgba8888, SKAlphaType.Premul );
        var node = new DisplayNode( new( NodeLayer.Document, "shape", 0, shape.Id ), default, NodeSpace.World, shape );
        var look = new BoardBackground( new( ground, ground, ground ) );
        ImmutableArray<DisplayNode> frame = [
            new( new( NodeLayer.Background, "scene", 0 ), new( 0, 0, 400, 200 ), NodeSpace.Screen, Backdrop.Of( BoardLook.Transparent, look ) ),
            new( new( NodeLayer.Document, "document", 0 ), default, NodeSpace.World, new DocumentVisual( [node], null ) )];

        composer.Render( pixels, frame, new( new( 400, 200 ) ) );

        var contrast = ground == 255 ? ( byte ) 0 : ( byte ) 255;

        Assert.Equal( new Rgba( contrast, contrast, contrast, 77 ), shape.TextStyle.Background );
        Assert.True( pixels.Pixels.Count( pixel => Math.Abs( pixel.Red - blended ) <= 1 && pixel.Red == pixel.Green && pixel.Green == pixel.Blue ) > 30 );
        Assert.Contains( pixels.Pixels, pixel => pixel.Red > 180 && pixel.Green < 80 && pixel.Blue < 80 );
    }

    private static JsonNode TextValue( ) => JsonNode.Parse( """
        {"x":30,"y":90,"text":"Contrast","color":{"r":0,"g":0,"b":0,"a":1},"size":24,
        "background_enabled":false,"wrap_width":null,"font_descriptor":{"family":"Sans","weight":"normal","style":"normal"}}
        """ )!;

    private static ImportedWork ReadReleaseShape( string tag, JsonNode value, byte? background = null )
    {
        var root = ReleasePayload( );
        var board = root["boards"]![0]!;
        if ( background is { } channel )
        {
            var level = channel / 255f;
            board["appearance"] = new JsonObject { ["background"] = new JsonObject { ["r"] = level, ["g"] = level, ["b"] = level, ["a"] = 1 } };
        }

        if ( tag == "Arrow" )
        {
            value["color"] = board["pages"]![0]!["shapes"]![0]!["shape"]!["Line"]!["color"]!.DeepClone( );
        }

        board["pages"]![0]!["shapes"] = new JsonArray( new JsonObject
        {
            ["id"] = 1,
            ["locked"] = false,
            ["created_at"] = 1791203540999,
            ["shape"] = new JsonObject { [tag] = value }
        } );

        return WayscriberSession.Read( Encoding.UTF8.GetBytes( root.ToJsonString( ) ), "wire-values" );
    }

    private static JsonNode ReleasePayload( ) => JsonNode.Parse( File.ReadAllText( ReleaseFixture( "main-a2bb723a.json" ) ) )!;
}
