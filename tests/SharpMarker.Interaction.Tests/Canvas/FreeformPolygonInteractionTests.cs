using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class FreeformPolygonInteractionTests
{
    [Fact]
    public void ASceneSwitchCancelsAnUnfinishedFreeformDraft( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Press( 200, 300 )
            .Release( )
            .Press( 300, 300 )
            .Release( )
            .Command( CommandNames.NewScene )
            .Press( 350, 350 )
            .Release( )
            .Key( TestKeys.Enter );

        Assert.Empty( s.Scene.Shapes );
        s.Command( CommandNames.PreviousScene );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void SwitchingToolsEndsTheFreeformPolygonHint( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Press( 200, 300 )
            .Release( );

        Assert.Contains( "Click points", s.App.State.Notices.Text, StringComparison.OrdinalIgnoreCase );
        s.Command( CommandNames.EnterPenMode );
        Assert.DoesNotContain( "Click points", s.App.State.Notices.Text ?? "", StringComparison.OrdinalIgnoreCase );
    }

    [Fact]
    public void FreeformVertexHandlesAreDistinctFromResizeGrips( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterFreeformPolygonMode );

        s
            .Press( 300, 250 )
            .Release( )
            .Press( 400, 250 )
            .Release( )
            .Press( 350, 350 )
            .Release( )
            .Key( TestKeys.Enter );

        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var vertex = Assert.Single( s
            .App.Build( )
            .Where( node => node.Key.Owner == "selection:vertex:0" ) );

        Assert.Equal( WidgetKind.VertexHandle, Assert.IsType<WidgetVisual>( vertex.Payload )
            .Kind );

        s.Move( vertex.Bounds.Center.X, vertex.Bounds.Center.Y );
        Assert.Equal( "crosshair", s
            .Effects.OfType<SetCursor>( )
            .Last( )
            .Shape );
    }
}
