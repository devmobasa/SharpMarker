using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Tests;

public sealed class DisplayListBuilderTests
{
    [Fact]
    public void BuildingGroupsLayersAndPreservesInsertionOrderWithinThem( )
    {
        var builder = new DisplayListBuilder( );
        var firstChrome = Node( NodeLayer.Chrome, 1 );
        var secondChrome = Node( NodeLayer.Chrome, 2 );
        var background = Node( NodeLayer.Background, 3 );
        builder.Add( firstChrome );
        builder.Add( background );
        builder.Add( secondChrome );

        Assert.Equal( new[] { background, firstChrome, secondChrome }, builder.Build( ).ToArray( ) );

        builder.Clear( );
        builder.Add( secondChrome );
        Assert.Same( secondChrome, Assert.Single( builder.Build( ) ) );
    }

    private static DisplayNode Node( NodeLayer layer, long id ) => new( new( layer, "test", id ), default, NodeSpace.World, "payload" );
}
