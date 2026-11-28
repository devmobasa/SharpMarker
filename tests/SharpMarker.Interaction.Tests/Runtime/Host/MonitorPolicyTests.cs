using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

/// <summary>Which host holds the toolbar and keyboard across several monitors, and the order of the others.</summary>
public sealed class MonitorPolicyTests
{
    [Fact]
    public void TheToolbarsHostComesFirstAndTheOthersFollowInTheOrderTheyJoined( )
    {
        var f = new MonitorPolicyFixture( );

        Assert.Same( f.A, f.Policy.Toolbar );
        Assert.Equal( [f.B, f.C], f.Policy.Others );
        Assert.Equal( 3, f.Policy.MonitorCount );
        Assert.True( f.Policy.Across );
    }

    [Fact]
    public void TheMonitorTheToolbarLeavesTakesThePlaceOfTheOneItGoesTo( )
    {
        var f = new MonitorPolicyFixture( );

        f.Policy.MoveToolbarTo( f.C );

        Assert.Same( f.C, f.Policy.Toolbar );
        Assert.Equal( [f.B, f.A], f.Policy.Others );
    }

    [Fact]
    public void WhenTheToolbarsMonitorGoesTheToolbarGoesUnderThePointerElseToTheFirstOtherMonitor( )
    {
        var f = new MonitorPolicyFixture( );

        Assert.Same( f.C, f.Policy.ToolbarAfterClosing( f.C ) );
        Assert.Same( f.B, f.Policy.ToolbarAfterClosing( null ) );
        Assert.Same( f.B, f.Policy.ToolbarAfterClosing( f.A ) );
    }

    [Fact]
    public void ASharedCanvasStaysSharedWhenOnlyOneMonitorIsLeft( )
    {
        var f = new MonitorPolicyFixture( );

        f.Policy.Leave( f.B );
        f.Policy.Leave( f.C );

        Assert.Empty( f.Policy.Others );
        Assert.False( f.Policy.Across );
        Assert.Equal( 1, f.Policy.MonitorCount );
        Assert.True( f.Policy.AcrossShowing );
    }

    [Fact]
    public void ASingleShowingHasOnlyTheToolbarsHostAndNoSharedCanvas( )
    {
        var f = new MonitorPolicyFixture( );
        var policy = new MonitorPolicy<StandInHost>( f.S.App, f.Clock, f, pagePerMonitor: null );

        policy.Open( f.A );

        Assert.Same( f.A, policy.Toolbar );
        Assert.False( policy.Across );
        Assert.False( policy.AcrossShowing );
        Assert.Equal( 1, policy.MonitorCount );
    }

    [Fact]
    public void AHostSitsAtItsPlaceRelativeToTheToolbars( )
    {
        var f = new MonitorPolicyFixture( );

        Assert.Equal( new Vector2( 800, 0 ), f.Policy.PlaceOf( f.C ) );

        f.Policy.MoveToolbarTo( f.B );

        Assert.Equal( new Vector2( 400, 0 ), f.Policy.PlaceOf( f.C ) );
        Assert.Equal( new Vector2( -400, 0 ), f.Policy.PlaceOf( f.A ) );
    }
}
