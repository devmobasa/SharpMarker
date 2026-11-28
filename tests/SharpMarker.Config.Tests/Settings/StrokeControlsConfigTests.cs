using System.Text.Json.Nodes;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class StrokeControlsConfigTests
{
    [Theory]
    [InlineData( "panel", ToolbarStrokeControls.Panel, "panel" )]
    [InlineData( "meter", ToolbarStrokeControls.Meter, "meter" )]
    [InlineData( "meters", ToolbarStrokeControls.Meter, "meter" )]
    [InlineData( "stepper", ToolbarStrokeControls.Stepper, "stepper" )]
    [InlineData( "steppers", ToolbarStrokeControls.Stepper, "stepper" )]
    public void StrokeControlsAcceptWayscriberAliasesAndWriteCanonicalTokens( string input, ToolbarStrokeControls expected, string token )
    {
        var root = Directory.CreateTempSubdirectory( "sm-stroke-controls-" );
        try
        {
            var store = new ConfigurationStore( new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName ) );
            Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
            File.WriteAllText( store.WritePath, "{\"toolbar\":{\"strokeControls\":\"" + input + "\"}}" );
            var loaded = store.Load( );
            Assert.Empty( loaded.Issues );
            Assert.Equal( expected, loaded.Config.Toolbar.StrokeControls );
            var written = JsonNode.Parse( ConfigurationStore.Format( loaded.Config ) )!;
            Assert.Equal( token, written["toolbar"]!["strokeControls"]!.GetValue<string>( ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void TheDefaultAndAnInvalidProgrammaticModeUseThePanel( )
    {
        Assert.Equal( ToolbarStrokeControls.Panel, new AppConfig( ).Toolbar.StrokeControls );
        Assert.Equal( ToolbarStrokeControls.Panel, new ToolbarConfig { StrokeControls = ( ToolbarStrokeControls ) 99 }.Normalize( ).StrokeControls );
    }
}
