using SharpMarker.Interaction.Notices;
using SharpMarker.TestSupport;
using static SharpMarker.Interaction.Tests.OnboardingTests;

namespace SharpMarker.Interaction.Tests;

public sealed class TourPermissionTests
{
    [Fact]
    public void ThePermissionCardOpensSetupAndPassesWhenTheHostReportsTheGrant( )
    {
        var s = Scenario.Start( size: new( 1000, 700 ) );
        var opened = 0;
        s.App.ConfigureTourPermission( ( ) => opened++ );
        s.App.ConfigureOnboarding( new( ) { Step = 5 } );
        var permission = Card( s )!;
        Assert.Equal( "Screen Recording · 0 of 1 granted", permission.Title );

        Click( s, TourCardLayout.LaterBox( permission.Panel ) );
        Assert.Equal( 1, opened );

        s.Key( TestKeys.Space );
        s.App.ConfigureTourPermission( null );
        s.Key( TestKeys.Space, pressed: false );

        var ready = Card( s );
        Assert.NotNull( ready );
        Assert.Equal( "Wayscriber is ready", ready.Title );

        s.Key( TestKeys.Space ).Key( TestKeys.Space, pressed: false );

        Assert.Null( Card( s ) );
    }
}
