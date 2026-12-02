using System.Text.Json.Nodes;
using SharpMarker.Domain;
using SharpMarker.Services.Import;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

public sealed partial class WayscriberImportTests
{
    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void ConvertsEverySupportedKindAndReportsUnsupportedObjectsAndHistory( )
    {
        const string shapes = """
                              [
                                {"Freehand":{"points":[[0.25,1.5],[20,30]],"thick":3}},
                                {"MarkerStroke":{"points":[[1,2],[3,4]],"thick":12,"color":{"r":1,"g":1,"b":0,"a":0.3}}},
                                {"FreehandPressure":{"points":[[1,2,2],[3,4,8]]}},
                                {"Line":{"x1":1,"y1":2,"x2":30,"y2":40}},
                                {"Arrow":{"x1":1,"y1":2,"x2":30,"y2":40,"style":"double","head_at_end":false}},
                                {"Rect":{"x":10,"y":20,"w":40,"h":60,"fill":true}},
                                {"Ellipse":{"cx":100,"cy":150,"rx":20,"ry":30}},
                                {"Polygon":{"points":[[1,2],[30,40],[1,40]]}},
                                {"Text":{"x":10,"y":50,"text":"hello 世界","size":24,
                                  "font_descriptor":{"family":"Sans","weight":"bold","style":"italic"}}},
                                {"BlurRect":{"x":10,"y":20,"w":40,"h":60,"style":"black-out","strength":20}},
                                {"Spotlight":{"cx":20,"cy":30,"rx":10,"ry":10}},
                                {"FutureShape":{}},
                                {"Rect":{"x":0,"y":0,"w":-1,"h":2}}
                              ]
                              """;
        var payload = JsonNode.Parse( """
                                     {"version":8,"active_board_id":"lesson","boards":[{"id":"lesson","appearance":{
                                     "background":{"r":0.1,"g":0.2,"b":0.3,"a":1},"grid":{"kind":"cartesian","spacing":32}},
                                     "pages":[{"page_name":"My lesson","view_offset":[15,-8],
                                     "shapes":[],"undo_stack":[{}]}],"active_page":0}],"tool_state":{}}
                                     """ )!;
        payload["boards"]![0]!["pages"]![0]!["shapes"] = JsonNode.Parse( shapes );
        var png = ScenePngBuilder.Image( 2, 2, PngColor.Rgba, ( _, _ ) => SKColors.Blue );
        var image = JsonNode.Parse( """
                                   {"Image":{"x":50,"y":60,"w":20,"h":30,"data":{
                                   "width":2,"height":2,"mime_type":"image/png","bytes":""}}}
                                   """ )!;
        image["Image"]!["data"]!["bytes"] = Convert.ToBase64String( png );
        payload["boards"]![0]!["pages"]![0]!["shapes"]!.AsArray( ).Add( image );
        File.WriteAllText( Path.Combine( Source, "lesson.wayscriber-session" ), payload.ToJsonString( ) );

        var result = WayscriberImport.Run( Destination, Path.Combine( Source, "absent.toml" ), [Source], dryRun: false );

        Assert.True( result.ImportedSessions == 1, string.Join( "\n", result.Entries ) );
        Assert.Equal( 11, result.ImportedShapes );
        Assert.Equal( 5, result.Entries.Count( entry => entry.Disposition == SharpMarker.Config.ImportDisposition.Skipped ) );
        Assert.Single( result.Entries, entry => entry.Disposition == SharpMarker.Config.ImportDisposition.Invalid );
        using var store = new SessionStore( Assert.Single( Directory.GetFiles( Destination.SessionsDirectory, "*.wayscriber" ) ) );
        var loaded = store.Load( );
        Assert.True( loaded.Success );
        using var owned = loaded.Value!;
        var page = owned.Session.Document.Scenes.Single( page => page.Name == "My lesson" );
        Assert.Equal( page.Id, owned.Session.Document.ActiveScene );
        Assert.Equal( new Vector2( 15, -8 ), owned.Session.PageOffsets[page.Id] );
        Assert.Equal( PaperKind.Grid, owned.Session.Document.BoardOf( page ).Look.Paper.Kind );
        Assert.Equal( new Rgba( 26, 51, 77 ), owned.Session.Document.BoardOf( page ).Look.Color );
        var strokes = page.Shapes.OfType<StrokeShape>( ).ToArray( );
        Assert.Equal( new Point2( 0.25f, 1.5f ), strokes[0].Points[0] );
        Assert.Equal( StrokeKind.Highlighter, strokes[1].Kind );
        Assert.Equal( 77, strokes[1].Style.Stroke.A );
        Assert.Equal( 8, strokes[2].Style.Width );
        Assert.Equal( [0.25f, 1f], strokes[2].Pressure!.Value );
        Assert.Equal( ArrowHeads.Both, Assert.Single( page.Shapes.OfType<ArrowShape>( ) ).Heads );
        Assert.Equal( new Point2( 80, 120 ), Assert.Single( page.Shapes.OfType<EllipseShape>( ) ).Placement.Origin );
        var text = Assert.Single( page.Shapes.OfType<TextShape>( ) );
        Assert.Equal( "hello 世界", text.Text );
        Assert.Equal( 32, text.TextStyle.Size );
        Assert.Equal( 700, text.TextStyle.Weight );
        Assert.True( text.TextStyle.Italic );
        Assert.True( text.Placement.Origin.Y < 50 );
        Assert.Equal( new Size2( 20, 30 ), Assert.Single( page.Shapes.OfType<ImageShape>( ) ).Size );
        Assert.Equal( RedactionMode.BlackOut, Assert.Single( page.Shapes.OfType<RedactionShape>( ) ).Mode );
        var asset = Assert.Single( owned.Session.Document.Assets ).Key;
        using var content = new MemoryStream( );
        owned.RetainedAssets[asset].CopyTo( content, TestContext.Current.CancellationToken );
        Assert.Equal( png, content.ToArray( ) );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void ChangedSourceMakesAnotherCopyAndKeepsEditedImportedWork( )
    {
        var source = Path.Combine( Source, "session-wayland-1.json" );
        File.WriteAllText( source, Session( 8 ) );
        var config = Path.Combine( Source, "absent.toml" );
        Assert.Equal( 1, WayscriberImport.Run( Destination, config, [Source], false ).ImportedSessions );
        var path = Assert.Single( Directory.GetFiles( Destination.SessionsDirectory, "*.wayscriber" ) );
        using ( var store = new SessionStore( path ) )
        {
            using var loaded = store.Load( ).Value!;
            var page = loaded.Session.Document.Scenes.Single( scene => !scene.Shapes.IsEmpty );
            var line = Assert.IsType<LineShape>( Assert.Single( page.Shapes ) );
            var editedPage = page with { Shapes = [line with { End = new( 500, 600 ) }] };
            var document = loaded.Session.Document with { Scenes = loaded.Session.Document.Scenes.Replace( page, editedPage ) };

            Assert.True( store.Save( loaded.Session with { Document = document }, loaded.Revision ).Success );
        }

        var repeated = WayscriberImport.Run( Destination, config, [Source], false );
        using ( var store = new SessionStore( path ) )
        {
            using var loaded = store.Load( ).Value!;
            var line = Assert.Single( loaded.Session.Document.Scenes.SelectMany( scene => scene.Shapes ).OfType<LineShape>( ) );

            Assert.Equal( new Point2( 500, 600 ), line.End );
        }

        Assert.Equal( 0, repeated.ImportedSessions );
        Assert.Contains( repeated.Entries, entry => entry.Disposition == SharpMarker.Config.ImportDisposition.Existing );
        var original = Snapshot( Destination.SessionsDirectory );
        File.AppendAllText( source, "\n" );

        Assert.Equal( 1, WayscriberImport.Run( Destination, config, [Source], false ).ImportedSessions );
        Assert.Equal( 2, Directory.GetFiles( Destination.SessionsDirectory, "*.wayscriber" ).Length );
        Assert.All( original, file => Assert.Contains( file, Snapshot( Destination.SessionsDirectory ) ) );
    }
}
