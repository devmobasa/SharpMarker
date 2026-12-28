using System.Collections.Immutable;
using System.Text;
using System.Text.Json.Nodes;
using SkiaSharp;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Rendering;
using Wayscriber.Services.Import;
using Wayscriber.Services.Persistence;

namespace Wayscriber.Services.Tests;

public sealed partial class WayscriberImportTests
{
    [Theory]
    [InlineData( 6f, 10f )]
    [InlineData( 15f, 20f )]
    [InlineData( 30f, 28f )]
    [InlineData( null, 16f )]
    public void ArrowLabelImportsValueClampsSizeAndEmitsNoSkippedEntry( float? points, float expectedSize )
    {
        var label = BadgeLabel( 4, points, "Monospace", "italic" );
        var value = ArrowValue( );
        value["label"] = label;

        var imported = ReadReleaseShape( "Arrow", value, locked: true );

        var page = imported.Session.Document.Scenes.Single( scene => !scene.Shapes.IsEmpty );
        var arrow = Assert.Single( page.Shapes.OfType<ArrowShape>( ) );
        Assert.Empty( imported.Entries );
        Assert.Equal( 4, arrow.Label );
        Assert.Equal( expectedSize, arrow.LabelSize, 3 );
        Assert.True( arrow.Locked );
        Assert.Equal( 5, page.NextArrowLabel );
        Assert.Equal( 1, page.NextCallout );
    }

    [Fact]
    public void AbsentAndNullArrowLabelsLeaveLabelUnsetAndCounterAtOne( )
    {
        var withoutLabel = ArrowValue( );
        var nullLabel = ArrowValue( );
        nullLabel["label"] = null;

        var imported = ReadReleaseShapes( [("Arrow", withoutLabel, false), ("Arrow", nullLabel, false)] );

        var page = imported.Session.Document.Scenes.Single( scene => !scene.Shapes.IsEmpty );
        var arrows = page.Shapes.OfType<ArrowShape>( ).ToArray( );
        Assert.Empty( imported.Entries );
        Assert.Equal( 2, arrows.Length );
        Assert.All( arrows, arrow =>
        {
            Assert.Null( arrow.Label );
            Assert.Equal( 16, arrow.LabelSize );
        } );

        Assert.Equal( 1, page.NextArrowLabel );
    }

    [Fact]
    public void CorruptArrowLabelsFailOnlyTheirShape( )
    {
        string[] badLabels =
        [
            """ "1" """, "true", "[]", "{}", """{"value":0,"size":15}""", """{"value":-1,"size":15}""",
            """{"value":2147483648,"size":15}""", """{"value":1.5,"size":15}""", """{"value":"1","size":15}""",
            """{"value":1,"size":0}""", """{"value":1,"size":-4}""", """{"value":1,"size":null}""",
            """{"value":1,"size":"15"}""", """{"value":1,"size":1e10}"""
        ];

        foreach ( var bad in badLabels )
        {
            var arrow = ArrowValue( );
            arrow["label"] = JsonNode.Parse( bad );

            var imported = ReadReleaseShapes( [("Arrow", arrow, false), ("Line", ValidLineValue( ), false)] );

            var page = imported.Session.Document.Scenes.Single( scene => !scene.Shapes.IsEmpty );
            Assert.Equal( 1, imported.Shapes );
            Assert.Single( page.Shapes.OfType<LineShape>( ) );
            Assert.Equal( 1, page.NextArrowLabel );
            var entry = Assert.Single( imported.Entries );
            Assert.Equal( "Arrow", entry.Source );
            Assert.Equal( ImportDisposition.Invalid, entry.Disposition );
        }
    }

    [Theory]
    [InlineData( 1f, 2f )]
    [InlineData( 16.5f, 20f )]
    [InlineData( 600f, 500f )]
    [InlineData( null, 18f )]
    public void StepMarkerImportsAsCalloutWithClampedRadiusAndNativeBadgeStyle( float? points, float expectedRadius )
    {
        var marker = StepMarkerValue( 7, points );

        var imported = ReadReleaseShape( "StepMarker", marker, locked: true );

        var page = imported.Session.Document.Scenes.Single( scene => !scene.Shapes.IsEmpty );
        var callout = Assert.Single( page.Shapes.OfType<CalloutShape>( ) );
        Assert.Empty( imported.Entries );
        Assert.Equal( new Point2( 160, 110 ), callout.Placement.Origin );
        Assert.Equal( 7, callout.Number );
        Assert.Equal( expectedRadius, callout.Radius, 3 );
        Assert.Equal( new Rgba( 255, 64, 64 ), callout.Style.Stroke );
        Assert.Equal( new Rgba( 255, 64, 64 ), callout.Style.Fill );
        Assert.Equal( 2, callout.Style.Width );
        Assert.True( callout.Locked );
        Assert.Equal( 8, page.NextCallout );
        Assert.Equal( 1, page.NextArrowLabel );

        var kinds = KindCatalog.Create( );
        using var text = new SkiaTextLayoutEngine( );
        var context = new ShapeContext( text, _ => null );
        var recolored = Assert.IsType<CalloutShape>( kinds
            .For( callout )
            .SetProperty( callout, new( DrawingPropertyNames.Stroke ), new PropertyValue.Color( new Rgba( 64, 156, 255 ) ), context ) );

        Assert.Equal( new Rgba( 64, 156, 255 ), recolored.Style.Stroke );
        Assert.Equal( new Rgba( 64, 156, 255 ), recolored.Style.Fill );
    }

    [Theory]
    [InlineData( 1f, 0.25f, 0.25f, true )]
    [InlineData( 1f, 0.94f, 0.55f, false )]
    public void ImportedStepMarkerRendersFilledBadgeAndContrastingDigits( float red, float green, float blue, bool lightDigits )
    {
        var marker = StepMarkerValue( 8, 18f );
        marker["x"] = 100;
        marker["y"] = 100;
        marker["color"] = ColorJson( red, green, blue );

        var imported = ReadReleaseShape( "StepMarker", marker );
        var callout = Assert.Single( imported.Session.Document.Scenes.SelectMany( scene => scene.Shapes ).OfType<CalloutShape>( ) );
        using var pixels = RenderShape( callout, new Rgba( 128, 128, 128 ), 200, 200 );

        var expectedFill = callout.Style.Fill!.Value;
        Assert.Contains( pixels.Pixels, pixel => pixel.Red == expectedFill.R && pixel.Green == expectedFill.G && pixel.Blue == expectedFill.B );
        if ( lightDigits )
        {
            Assert.Contains( pixels.Pixels, pixel => pixel.Red > 240 && pixel.Green > 240 && pixel.Blue > 240 );
        }
        else
        {
            Assert.Contains( pixels.Pixels, pixel => pixel.Red < 20 && pixel.Green < 20 && pixel.Blue < 20 );
        }
    }

    [Fact]
    public void CorruptStepMarkersFailOnlyTheirShape( )
    {
        string[] badMarkers =
        [
            """{"x":10,"y":20,"color":{"r":1,"g":0,"b":0,"a":1}}""",
            """{"x":10,"y":20,"color":{"r":1,"g":0,"b":0,"a":1},"label":null}""",
            """{"x":10,"y":20,"color":{"r":1,"g":0,"b":0,"a":1},"label":"1"}""",
            """{"x":10,"y":20,"color":{"r":1,"g":0,"b":0,"a":1},"label":{"value":0,"size":16}}""",
            """{"x":10,"y":20,"color":{"r":1,"g":0,"b":0,"a":1},"label":{"value":-1,"size":16}}""",
            """{"x":10,"y":20,"color":{"r":1,"g":0,"b":0,"a":1},"label":{"value":2147483648,"size":16}}""",
            """{"x":10,"y":20,"color":{"r":1,"g":0,"b":0,"a":1},"label":{"value":1,"size":0}}""",
            """{"x":10,"y":20,"color":{"r":1,"g":0,"b":0,"a":1},"label":{"value":1,"size":-2}}""",
            """{"x":10,"y":20,"color":{"r":1,"g":0,"b":0,"a":1},"label":{"value":1,"size":null}}""",
            """{"x":10,"y":20,"color":{"r":1,"g":0,"b":0,"a":1},"label":{"value":1,"size":1e10}}""",
            """{"x":10,"y":20,"color":null,"label":{"value":1,"size":16}}""",
            """{"x":10,"y":20,"color":{"r":2,"g":0,"b":0,"a":1},"label":{"value":1,"size":16}}""",
            """{"x":1e10,"y":20,"color":{"r":1,"g":0,"b":0,"a":1},"label":{"value":1,"size":16}}"""
        ];

        foreach ( var bad in badMarkers )
        {
            var imported = ReadReleaseShapes( [("StepMarker", JsonNode.Parse( bad )!, false), ("Line", ValidLineValue( ), false)] );

            var page = imported.Session.Document.Scenes.Single( scene => !scene.Shapes.IsEmpty );
            Assert.Equal( 1, imported.Shapes );
            Assert.Single( page.Shapes.OfType<LineShape>( ) );
            Assert.Equal( 1, page.NextCallout );
            var entry = Assert.Single( imported.Entries );
            Assert.Equal( "StepMarker", entry.Source );
            Assert.Equal( ImportDisposition.Invalid, entry.Disposition );
        }
    }

    [Fact]
    public void PageCountersTrackHighestValidLabelsPerPageAndSaturateAtIntMaxValue( )
    {
        var invalidArrow = ArrowValue( );
        invalidArrow["bend"] = 5;
        invalidArrow["label"] = BadgeLabel( 99, 16 );

        var pageOneShapes = new JsonArray(
            WrapShape( "Arrow", LabeledArrowValue( 5, 16 ) ),
            WrapShape( "Arrow", ArrowValue( ) ),
            WrapShape( "Arrow", LabeledArrowValue( 2, 16 ) ),
            WrapShape( "Arrow", invalidArrow ),
            WrapShape( "StepMarker", StepMarkerValue( 4, 16 ) ),
            WrapShape( "StepMarker", StepMarkerValue( 1, 16 ) ),
            WrapShape( "StepMarker", StepMarkerValue( 88, 0 ) ) );

        var pageTwoShapes = new JsonArray( WrapShape( "Arrow", LabeledArrowValue( 2, 16 ) ) );

        var pageThreeShapes = new JsonArray(
            WrapShape( "Arrow", LabeledArrowValue( int.MaxValue, 16 ) ),
            WrapShape( "StepMarker", StepMarkerValue( int.MaxValue, 16 ) ) );

        var root = ReleasePayload( );
        root["boards"]![0]!["pages"] = new JsonArray(
            new JsonObject { ["page_name"] = "One", ["shapes"] = pageOneShapes },
            new JsonObject { ["page_name"] = "Two", ["shapes"] = pageTwoShapes },
            new JsonObject { ["page_name"] = "Max", ["shapes"] = pageThreeShapes } );

        var sourcePath = Path.Combine( Source, "counters.wayscriber-session" );
        File.WriteAllText( sourcePath, root.ToJsonString( ) );

        var result = WayscriberImport.Run( Destination, Path.Combine( Source, "absent.toml" ), [Source], dryRun: false );

        Assert.Equal( 1, result.ImportedSessions );
        Assert.Equal( 8, result.ImportedShapes );
        Assert.Equal( 2, result.Entries.Count( entry => entry.Disposition == ImportDisposition.Invalid ) );
        using var store = new SessionStore( Assert.Single( Directory.GetFiles( Destination.SessionsDirectory, "*.wayscriber" ) ) );
        var loaded = store.Load( );
        Assert.True( loaded.Success );
        using var owned = loaded.Value!;
        var one = owned.Session.Document.Scenes.Single( scene => scene.Name == "One" );
        var two = owned.Session.Document.Scenes.Single( scene => scene.Name == "Two" );
        var max = owned.Session.Document.Scenes.Single( scene => scene.Name == "Max" );
        Assert.Equal( 6, one.NextArrowLabel );
        Assert.Equal( 5, one.NextCallout );
        Assert.Equal( 3, two.NextArrowLabel );
        Assert.Equal( 1, two.NextCallout );
        Assert.Equal( int.MaxValue, max.NextArrowLabel );
        Assert.Equal( int.MaxValue, max.NextCallout );
    }

    [Fact]
    public void StickyNotesImportContrastingInkWrapWidthFontBaselineAndEmptyText( )
    {
        var lightDefaultWrap = StickyNoteValue( "Light note", 1f, 0.94f, 0.55f, size: 18f, wrapWidth: null );
        lightDefaultWrap["font_descriptor"]!["weight"] = "bold";
        lightDefaultWrap["font_descriptor"]!["style"] = "oblique";

        var smallNullWrap = StickyNoteValue( "Small note", 0.77f, 0.89f, 1f, size: 12f, wrapWidth: null );
        smallNullWrap["wrap_width"] = null;

        var darkExplicitWrap = StickyNoteValue( "Dark note", 0.1f, 0.15f, 0.25f, size: 18f, wrapWidth: 280 );
        var emptyNote = StickyNoteValue( "", 1f, 0.94f, 0.55f, size: 18f, wrapWidth: null );
        var longUnwrapped = StickyNoteValue( "A long single-line sticky note from 0.9 that should not re-wrap into multiple lines on import",
            1f, 0.94f, 0.55f, size: 18f, wrapWidth: null );

        var imported = ReadReleaseShapes(
        [
            ("StickyNote", lightDefaultWrap, true),
            ("StickyNote", smallNullWrap, false),
            ("StickyNote", darkExplicitWrap, false),
            ("StickyNote", emptyNote, false),
            ("StickyNote", longUnwrapped, false)
        ] );

        var page = imported.Session.Document.Scenes.Single( scene => !scene.Shapes.IsEmpty );
        var notes = page.Shapes.OfType<TextShape>( ).ToArray( );
        Assert.Empty( imported.Entries );
        Assert.Equal( 5, notes.Length );
        Assert.All( notes, note =>
        {
            Assert.True( StickyNotes.IsNote( note ) );
            Assert.False( note.TextStyle.Halo );
            Assert.True( note.Placement.Origin.Y < 90 );
        } );

        // light note with omitted wrap_width
        Assert.Equal( "Light note", notes[0].Text );
        Assert.Equal( new Rgba( 255, 240, 140 ), notes[0].TextStyle.Background );
        Assert.Equal( new Rgba( 32, 33, 36 ), notes[0].Style.Stroke );
        Assert.Equal( 24, notes[0].TextStyle.Size, 3 );
        Assert.Equal( 700, notes[0].TextStyle.Weight );
        Assert.True( notes[0].TextStyle.Italic );
        Assert.Equal( 264, notes[0].WrapWidth!.Value, 3 );
        Assert.True( notes[0].Locked );

        // small note with explicit null wrap_width hits the 220 px floor
        Assert.Equal( 16, notes[1].TextStyle.Size, 3 );
        Assert.Equal( 220, notes[1].WrapWidth!.Value, 3 );

        // dark note with explicit wrap_width uses white ink
        Assert.Equal( new Rgba( 26, 38, 64 ), notes[2].TextStyle.Background );
        Assert.Equal( new Rgba( 255, 255, 255 ), notes[2].Style.Stroke );
        Assert.Equal( 280, notes[2].WrapWidth!.Value, 3 );

        // empty sticky note stays valid and keeps note identity
        Assert.Equal( "", notes[3].Text );
        Assert.Equal( 264, notes[3].WrapWidth!.Value, 3 );

        // long unwrapped note keeps a single line instead of re-wrapping to 264 px
        Assert.True( notes[4].WrapWidth!.Value > 264 );
        using var metrics = new SkiaTextLayoutEngine( );
        Assert.Single( metrics.Layout( notes[4].Text, notes[4].TextStyle, notes[4].WrapWidth ).Lines );

        using var lightPixels = RenderShape( notes[0], new Rgba( 248, 249, 252 ), 400, 220 );
        using var darkPixels = RenderShape( notes[2], new Rgba( 248, 249, 252 ), 400, 220 );
        Assert.Contains( lightPixels.Pixels, pixel => pixel.Red < 60 && pixel.Green < 60 && pixel.Blue < 60 );
        Assert.Contains( darkPixels.Pixels, pixel => pixel.Red > 240 && pixel.Green > 240 && pixel.Blue > 240 );
    }

    [Fact]
    public void InvalidStickyNotesAreRejectedBeforeAllocatingNativeLayoutStructures( )
    {
        _ = ReadReleaseShape( "StickyNote", StickyNoteValue( "Warm up", 1f, 0.94f, 0.55f, size: 18f, wrapWidth: null ) );
        (string Field, double Value)[] geometry =
        [
            ("size", 0), ("size", 500), ("wrap_width", 0), ("wrap_width", -10), ("wrap_width", 1e10),
            ("wrap_width", double.MaxValue), ("x", 1e10), ("y", 1e10), ("x", double.MaxValue)
        ];

        var oversized = StickyNoteValue( new string( 'm', TextLimits.MaximumCharacters + 1 ), 1f, 0.94f, 0.55f, size: 18f, wrapWidth: null );
        AssertStickyNoteRejectedBeforeLayout( oversized );
        foreach ( var (field, value) in geometry )
        {
            var note = StickyNoteValue( new string( 'm', TextLimits.MaximumCharacters ), 1f, 0.94f, 0.55f, size: 18f, wrapWidth: null );
            note[field] = value;
            AssertStickyNoteRejectedBeforeLayout( note );
        }

        (string Field, string? Json)[] mutations =
        [
            ("text", null), ("text", "null"), ("text", "123"), ("background", null), ("background", """{"r":2,"g":0,"b":0,"a":1}"""),
            ("font_descriptor", null), ("font_descriptor", "null"), ("font_descriptor", """{"family":"   ","weight":"normal","style":"normal"}"""),
            ("wrap_width", "true"), ("wrap_width", """ "120" """), ("wrap_width", "{}")
        ];

        foreach ( var (field, json) in mutations )
        {
            var note = StickyNoteValue( "Note", 1f, 0.94f, 0.55f, size: 18f, wrapWidth: null );
            if ( json is null )
            {
                note.AsObject( ).Remove( field );
            }
            else
            {
                note[field] = JsonNode.Parse( json );
            }

            var result = ReadReleaseShape( "StickyNote", note );

            Assert.Equal( 0, result.Shapes );
            Assert.Contains( result.Entries, entry => entry.Source == "StickyNote" && entry.Disposition == ImportDisposition.Invalid );
        }
    }

    private static void AssertStickyNoteRejectedBeforeLayout( JsonNode note )
    {
        var root = ReleasePayload( );
        root["boards"]![0]!["pages"]![0]!["shapes"] = new JsonArray( new JsonObject { ["StickyNote"] = note } );
        var bytes = Encoding.UTF8.GetBytes( root.ToJsonString( ) );
        var before = GC.GetAllocatedBytesForCurrentThread( );

        var result = WayscriberSession.Read( bytes, "invalid-sticky-note" );
        var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;

        Assert.Equal( 0, result.Shapes );
        Assert.Contains( result.Entries, entry => entry.Source == "StickyNote" && entry.Disposition == ImportDisposition.Invalid );
        Assert.True( allocated < MaximumTextAdmissionAllocationBytes,
            $"An invalid sticky note must not build glyph/caret arrays; allocated {allocated} bytes." );
    }

    private static SKBitmap RenderShape( Shape shape, Rgba boardColor, int width, int height )
    {
        using var text = new SkiaTextLayoutEngine( );
        using var composer = new FrameComposer( text, colors: ( ) => InkColors.AsDrawn );
        var pixels = new SKBitmap( width, height, SKColorType.Rgba8888, SKAlphaType.Premul );
        var node = new DisplayNode( new( NodeLayer.Document, "shape", 0, shape.Id ), default, NodeSpace.World, shape );
        var board = new Backdrop( boardColor, null );
        ImmutableArray<DisplayNode> frame =
        [
            new( new( NodeLayer.Background, "scene", 0 ), new( 0, 0, width, height ), NodeSpace.Screen, board ),
            new( new( NodeLayer.Document, "document", 0 ), default, NodeSpace.World, new DocumentVisual( [node], null ) )
        ];

        composer.Render( pixels, frame, new( new( width, height ) ) );

        return pixels;
    }

    private static ImportedWork ReadReleaseShapes( (string Tag, JsonNode Value, bool Locked)[] items )
    {
        var root = ReleasePayload( );
        var shapes = new JsonArray( );
        for ( var index = 0; index < items.Length; index++ )
        {
            var (tag, value, locked) = items[index];
            shapes.Add( WrapShape( tag, value, locked, index + 1 ) );
        }

        root["boards"]![0]!["pages"]![0]!["shapes"] = shapes;

        return WayscriberSession.Read( Encoding.UTF8.GetBytes( root.ToJsonString( ) ), "annotations" );
    }

    private static JsonObject WrapShape( string tag, JsonNode value, bool locked = false, int id = 1 ) => new( )
    {
        ["id"] = id,
        ["locked"] = locked,
        ["created_at"] = 1791203540999,
        ["shape"] = new JsonObject { [tag] = value }
    };

    private static JsonObject ColorJson( float red, float green, float blue ) => new( )
    {
        ["r"] = red,
        ["g"] = green,
        ["b"] = blue,
        ["a"] = 1
    };

    private static JsonNode ArrowValue( ) => JsonNode.Parse( """
        {"x1":20,"y1":30,"x2":120,"y2":80,"color":{"r":1,"g":0,"b":0,"a":1},"thick":2,"arrow_length":20,"arrow_angle":26,"bend":0}
        """ )!;

    private static JsonNode LabeledArrowValue( int number, float size )
    {
        var arrow = ArrowValue( );
        arrow["label"] = BadgeLabel( number, size );

        return arrow;
    }

    private static JsonObject BadgeLabel( int number, float? size, string family = "Sans", string style = "normal" )
    {
        var label = new JsonObject
        {
            ["value"] = number,
            ["font_descriptor"] = new JsonObject { ["family"] = family, ["weight"] = "bold", ["style"] = style }
        };

        if ( size is { } points )
        {
            label["size"] = points;
        }

        return label;
    }

    private static JsonNode StepMarkerValue( int number, float? size ) => new JsonObject
    {
        ["x"] = 160,
        ["y"] = 110,
        ["color"] = ColorJson( 1, 0.25f, 0.25f ),
        ["label"] = BadgeLabel( number, size )
    };

    private static JsonNode StickyNoteValue( string text, float red, float green, float blue, float size, int? wrapWidth )
    {
        var note = new JsonObject
        {
            ["x"] = 40,
            ["y"] = 90,
            ["text"] = text,
            ["background"] = ColorJson( red, green, blue ),
            ["size"] = size,
            ["font_descriptor"] = new JsonObject { ["family"] = "Sans", ["weight"] = "normal", ["style"] = "normal" }
        };

        if ( wrapWidth is { } width )
        {
            note["wrap_width"] = width;
        }

        return note;
    }

    private static JsonNode ValidLineValue( ) => JsonNode.Parse( """
        {"x1":0,"y1":0,"x2":100,"y2":0,"color":{"r":1,"g":0,"b":0,"a":1},"thick":2}
        """ )!;
}
