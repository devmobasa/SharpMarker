using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class SceneRenamePresentationTests
{

    [Fact]
    public void RenamePromptDoesNotOverlapToolbarOrStatus( )
    {
        var app = Scenario
            .Start( )
            .Command( CommandNames.RenameScene );

        var frame = app.App.Build( );
        var prompt = frame.Single( node => node.Key.Owner == "rename" );
        var panels = frame
            .Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) && node.Payload is WidgetVisual { Kind: "Panel" } )
            .ToArray( );

        Assert.NotEmpty( panels );
        Assert.All( panels, panel => Assert.True( prompt.Bounds.Top >= panel.Bounds.Bottom + 8 ) );
        Assert.True( prompt.Bounds.Bottom <= 568 );
    }

    [Fact]
    public void RenameCursorRectangleEqualsThePaintedPrompt( )
    {
        var scenario = Scenario
            .Start( size: new( 220, 150 ) )
            .Command( CommandNames.RenameScene );

        var prompt = Assert.Single( scenario
            .App.Build( )
            .Where( n => n.Payload is WidgetVisual { Kind: "TextField" } ) );

        var effect = Assert.Single( scenario.Effects.OfType<EnableTextInput>( ) );
        Assert.Equal( prompt.Bounds, effect.CursorRect );
    }
}
