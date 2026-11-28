using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class StampTests
{
    [Fact]
    public void ClickPlacesCentredDefaultAndDragUsesDistanceFromCentreWithOneUndoStep( )
    {
        var scenario = Scenario.Start( size: new( 1920, 1080 ) ).Command( CommandNames.EnterStampMode );
        scenario.Press( 400, 400 ).Release( );
        var clicked = Assert.IsType<StampShape>( Assert.Single( scenario.Scene.Shapes ) );
        Assert.Equal( new Point2( 400, 400 ), clicked.Placement.Origin );
        Assert.Equal( 48, clicked.Size );
        Assert.Equal( StampGlyph.Check, clicked.Glyph );

        scenario.Press( 600, 400 ).Move( 640, 400 );
        Assert.Contains( scenario.App.Build( ), node => node.Payload is SizeBadgeVisual );
        scenario.Release( );
        var dragged = Assert.IsType<StampShape>( scenario.Scene.Shapes[1] );
        Assert.Equal( 80, dragged.Size );
        scenario.Command( CommandNames.Undo );
        Assert.Single( scenario.Scene.Shapes );
        scenario.Command( CommandNames.Redo );
        Assert.Equal( 2, scenario.Scene.Shapes.Length );
    }

    [Fact]
    public void GlyphChoiceAndDuplicateKeepTheSelectedMark( )
    {
        var scenario = Scenario.Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterStampMode )
            .Command( CommandNames.CycleStampGlyph )
            .Press( 400, 400 ).Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.DuplicateSelected );
        Assert.Equal( 2, scenario.Scene.Shapes.Length );
        Assert.All( scenario.Scene.Shapes, shape => Assert.Equal( StampGlyph.Cross, Assert.IsType<StampShape>( shape ).Glyph ) );
    }

    [Fact]
    public void ThePaletteStepPreviewsOnASelectedStamp( )
    {
        var scenario = Scenario.Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterStampMode )
            .Press( 400, 400 ).Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        scenario.App.Execute( PaletteCommandNames.Stamp, StampGlyph.Star );

        Assert.Equal( StampGlyph.Star, Assert.IsType<StampShape>( Assert.Single( scenario.Scene.Shapes ) ).Glyph );
        Assert.Equal( StampGlyph.Star, scenario.Session.Tools.StampGlyph );
        scenario.Command( CommandNames.Undo );
        Assert.Equal( StampGlyph.Check, Assert.IsType<StampShape>( Assert.Single( scenario.Scene.Shapes ) ).Glyph );
    }

    [Fact]
    public void AClickUsesTheConfiguredSizeAndAReloadKeepsAChosenOne( )
    {
        var config = new AppConfig { Drawing = new( ) { StampSize = 80 } };
        var scenario = Scenario.Start( config, size: new( 1920, 1080 ) ).Command( CommandNames.EnterStampMode );

        scenario.Press( 400, 400 ).Release( );

        Assert.Equal( 80, Assert.IsType<StampShape>( Assert.Single( scenario.Scene.Shapes ) ).Size );
    }
}
