using System.Text.Json.Nodes;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

/// <summary>The wait before the board peek's strip shows: its default, its range, and that a choice is kept in the file.</summary>
public sealed class BoardPeekDelayConfigTests
{
    [Theory]
    [InlineData( 150, 150 )]
    [InlineData( 0, 0 )]
    [InlineData( -20, 0 )]
    [InlineData( 5000, 1000 )]
    public void TheWaitIsKeptWithinItsRange( int written, int expected )
    {
        Assert.Equal( expected, new BoardsConfig { PeekDelayMs = written }.Normalize( ).PeekDelayMs );
    }

    [Theory]
    [InlineData( "{}", 150 )]
    [InlineData( """{"boards":{"peekDelayMs":220}}""", 220 )]
    public void TheWaitIs150MsByDefaultAndRoundTrips( string json, int expected )
    {
        var root = Directory.CreateTempSubdirectory( "sm-board-peek-" );
        try
        {
            var store = new ConfigurationStore( new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName ) );
            Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
            File.WriteAllText( store.WritePath, json );

            var loaded = store.Load( );

            Assert.Empty( loaded.Issues );
            Assert.Equal( expected, loaded.Config.Boards.PeekDelayMs );
            var saved = JsonNode.Parse( ConfigurationStore.Format( loaded.Config ) )!["boards"]!["peekDelayMs"]!.GetValue<int>( );
            Assert.Equal( expected, saved );
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }
}
