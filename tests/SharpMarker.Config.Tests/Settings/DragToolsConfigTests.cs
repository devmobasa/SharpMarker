using System.Text.Json.Nodes;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class DragToolsConfigTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-drag-config-" );

    private ConfigurationStore Store => new( new AppPaths( _root.FullName, _root.FullName, _root.FullName, _root.FullName ) );

    public DragToolsConfigTests( ) => Directory.CreateDirectory( Path.GetDirectoryName( Store.WritePath )! );

    [Theory]
    [InlineData( "{}", true )]
    [InlineData( "{\"drawing\":{\"shapeDragModifierKeys\":false}}", false )]
    [InlineData( "{\"drawing\":{\"shapeDragModifierKeys\":true}}", true )]
    public void ShapeDragModifierKeysDefaultOnAndRoundTrip( string json, bool expected )
    {
        File.WriteAllText( Store.WritePath, json );
        var loaded = Store.Load( );
        Assert.Empty( loaded.Issues );
        Assert.True( Store.SaveSnapshot( loaded ).Success );

        var written = JsonNode.Parse( ConfigurationStore.Format( Store.Load( ).Config ) )!;
        var value = written["drawing"]!["shapeDragModifierKeys"];
        Assert.NotNull( value );
        Assert.Equal( expected, value.GetValue<bool>( ) );
        Assert.Equal( ConfigurationStore.Format( loaded.Config ), ConfigurationStore.Format( Store.Load( ).Config ) );
    }

    [Theory]
    [InlineData( "\"false\"" )]
    [InlineData( "0" )]
    [InlineData( "null" )]
    public void ShapeDragModifierKeysRejectNonBooleansWithoutLosingOtherSettings( string invalid )
    {
        File.WriteAllText( Store.WritePath, "{\"drawing\":{\"shapeDragModifierKeys\":" + invalid + ",\"fontSize\":28}}" );
        var loaded = Store.Load( );

        Assert.Contains( loaded.Issues, issue => issue.Key == "drawing.shapeDragModifierKeys" && issue.Error == SettingsError.InvalidValue );
        var written = JsonNode.Parse( ConfigurationStore.Format( loaded.Config ) )!;
        Assert.True( written["drawing"]!["shapeDragModifierKeys"]!.GetValue<bool>( ) );
        Assert.Equal( 28, loaded.Config.Drawing.FontSize );
    }

    [Theory]
    [InlineData( "dragTool", "Pen" )]
    [InlineData( "shiftDragTool", "Line" )]
    [InlineData( "ctrlDragTool", "Rectangle" )]
    [InlineData( "ctrlShiftDragTool", "Arrow" )]
    [InlineData( "tabDragTool", "Ellipse" )]
    public void EveryFlatSlotRejectsUnknownToolsAndKeepsItsOwnDefault( string key, string expected )
    {
        foreach ( var invalid in new[] { "\"unknown\"", "\"FreeformPolygon\"", "\"Text\"", "\"default\"", "999", "\"3\"", "null" } )
        {
            File.WriteAllText( Store.WritePath, "{\"drawing\":{\"" + key + "\":" + invalid + ",\"fontSize\":28}}" );
            var loaded = Store.Load( );
            var written = JsonNode.Parse( ConfigurationStore.Format( loaded.Config ) )!;

            Assert.Contains( loaded.Issues, issue => issue.Key == "drawing." + key && issue.Error == SettingsError.InvalidValue );
            Assert.Equal( expected, written["drawing"]![key]!.GetValue<string>( ) );
            Assert.Equal( 28, loaded.Config.Drawing.FontSize );
        }
    }

    [Fact]
    public void FlatMappingsAndPartialButtonOverridesSurviveAFileRoundTrip( )
    {
        File.WriteAllText( Store.WritePath, """
            {"drawing":{"dragTool":"Arrow","shiftDragTool":"Eraser","ctrlDragTool":"Pen",
            "ctrlShiftDragTool":"Polygon","tabDragTool":"Highlighter","dragTools":{
            "left":{"shiftDragColor":"blue","tabDragTool":"Line"},
            "right":{"dragTool":"Rectangle","dragColor":"#12345678"},
            "middle":{"ctrlDragTool":"ShapePen","ctrlDragColor":"yellow"}}}}
            """ );

        var loaded = Store.Load( );
        Assert.Empty( loaded.Issues );
        var drawing = loaded.Config.Drawing;
        Assert.Equal( new DragBinding( DragTool.Arrow, null ), drawing.LeftDragBinding( DragModifier.None ) );
        Assert.Equal( new DragBinding( DragTool.Eraser, "blue" ), drawing.LeftDragBinding( DragModifier.Shift ) );
        Assert.Equal( new DragBinding( DragTool.Pen, null ), drawing.LeftDragBinding( DragModifier.Ctrl ) );
        Assert.Equal( new DragBinding( DragTool.Polygon, null ), drawing.LeftDragBinding( DragModifier.CtrlShift ) );
        Assert.Equal( new DragBinding( DragTool.Line, null ), drawing.LeftDragBinding( DragModifier.Tab ) );
        Assert.Equal( DragTool.Default, drawing.DragTools.Right.ShiftDragTool );
        Assert.Equal( DragTool.Default, drawing.DragTools.Middle.DragTool );
        Assert.True( Store.SaveSnapshot( loaded ).Success );
        var reloaded = Store.Load( );
        Assert.Empty( reloaded.Issues );
        Assert.Equal( ConfigurationStore.Format( loaded.Config ), ConfigurationStore.Format( reloaded.Config ) );
        var written = JsonNode.Parse( File.ReadAllText( Store.WritePath ) )!;
        Assert.Null( written["drawing"]!["dragTools"]!["middle"]!["dragTool"] );
        Assert.Equal( "#12345678", written["drawing"]!["dragTools"]!["right"]!["dragColor"]!.GetValue<string>( ) );
    }

    [Theory]
    [InlineData( "{\"dragTool\":\"Text\"}", "dragTool" )]
    [InlineData( "{\"dragTool\":999}", "dragTool" )]
    [InlineData( "{\"dragColor\":\"not-a-color\"}", "dragColor" )]
    public void AnInvalidButtonFieldLeavesItsSiblingsUsable( string fields, string key )
    {
        File.WriteAllText( Store.WritePath, "{\"drawing\":{\"dragTools\":{\"right\":" + fields + ",\"middle\":{\"dragTool\":\"Line\"}}}}" );

        var loaded = Store.Load( );

        Assert.Contains( loaded.Issues, issue => issue.Key == "drawing.dragTools.right." + key && issue.Error == SettingsError.InvalidValue );
        Assert.Equal( new DragButtonConfig( ), loaded.Config.Drawing.DragTools.Right );
        Assert.Equal( DragTool.Line, loaded.Config.Drawing.DragTools.Middle.DragTool );
    }

    public void Dispose( ) => _root.Delete( true );
}
