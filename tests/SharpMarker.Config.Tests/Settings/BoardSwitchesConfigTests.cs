using System.Text.Json.Nodes;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class BoardSwitchesConfigTests
{
    [Fact]
    public void SlotKeysMakeNoBoardsAndBoardsMoveAndSayMovedByDefault( )
    {
        var boards = new BoardsConfig( ).Normalize( );

        Assert.False( boards.AutoCreate );
        Assert.True( boards.PanEnabled );
        Assert.True( boards.ShowPanBadge );
    }

    [Fact]
    public void AuthoredBoardSwitchesRoundTripThroughTheStore( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-board-switches-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Directory.CreateDirectory( Path.GetDirectoryName( paths.Config )! );
            File.WriteAllText( paths.Config, """{"boards":{"autoCreate":true,"panEnabled":false,"showPanBadge":false}}""" );

            var loaded = store.Load( );
            Assert.Empty( loaded.Issues );
            Assert.True( store.Save( loaded.Config ).Success );

            var saved = JsonNode.Parse( File.ReadAllText( paths.Config ) )!["boards"]!;
            Assert.True( saved["autoCreate"]!.GetValue<bool>( ) );
            Assert.False( saved["panEnabled"]!.GetValue<bool>( ) );
            Assert.False( saved["showPanBadge"]!.GetValue<bool>( ) );
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }
}
