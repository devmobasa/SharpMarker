using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class NoticeButtonTests
{
    [Fact]
    public void ASessionLoadNoticeOffersSettingsEvenWithTheStatusBarHidden( )
    {
        var drawn = Scenario.StartCanvas( );
        for ( var index = 0; index < 3; index++ )
        {
            drawn
                .Press( 300, 100 + index * 30 )
                .Move( 350, 120 + index * 30 )
                .Release( );
        }

        var config = new AppConfig { Overlay = new( ) { ShowStatusBar = false }, Session = new( ) { MaxShapesPerPage = 1 } };
        var s = Scenario.Start( config );
        s.App.ConfigureSessions( new( "Current", FileOperationsAvailable: true, AtHome: false ) );
        s.Command( CommandNames.OpenSessionPanel );
        var home = s.App
            .Build( )
            .Single( node => node.Payload is WidgetVisual { Label: "Default session" } ).Bounds.Center;
        s
            .Press( home.X, home.Y )
            .Release( );
        var request = Assert.Single( s.Effects.OfType<SessionFileRequest>( ) );

        s.Complete( request, new SessionFileResolved( drawn.Session, true, true, "Opened" ) );

        Assert.False( s.App.NoticeToastShown );
        Assert.Contains( "This page has 3 shapes, above the limit of 1", s.DisplayText( ), StringComparison.Ordinal );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Settings" } );
    }
}
