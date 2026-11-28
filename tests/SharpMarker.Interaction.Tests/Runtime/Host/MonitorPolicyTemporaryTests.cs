using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

public sealed class MonitorPolicyTemporaryTests
{
    [Fact]
    public void ATemporaryMonitorShowsThePrimaryPageAndCannotWriteAPageBindingEvenAfterTakingTheToolbar( )
    {
        var kept = Scene.Create( "Kept" );
        var f = new MonitorPolicyFixture( MonitorPolicyFixture.WithPages( kept ) ) { PagePerMonitor = true };
        f.S.App.BindView( "B", kept.Id );
        f.Policy.TakeArrangement( new( [new( 1, "A" ), new( 2, null ), new( 3, "C" )] ) );

        Assert.Null( f.Policy.OwnPageOf( f.B ) );
        f.Policy.ShowOwnPage( f.B );
        Assert.Empty( f.Performed );
        Assert.NotEqual( kept.Id, f.S.Scene.Id );

        var bindings = f.S.Session.ViewPages;
        f.Policy.MoveToolbarTo( f.B );
        f.Policy.KeepActivePage( );

        Assert.Same( bindings, f.S.Session.ViewPages );
        Assert.Equal( kept.Id, f.S.Session.ViewPages["B"] );
    }
}
