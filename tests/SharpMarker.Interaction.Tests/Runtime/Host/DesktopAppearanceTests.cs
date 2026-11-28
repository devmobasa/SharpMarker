using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The portal's answer about the desktop's scheme, accent and reduced motion changes only those fields. It arrives after every start and
/// reload, possibly in the middle of a stroke, so it must not reload the configuration, which cancels the stroke and puts the toolbar back.
/// </summary>
public sealed class DesktopAppearanceTests
{
    [Fact]
    public void ANewAppearanceMidStrokeKeepsTheStrokeAndTheMovedToolbar( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ) )
            .Press( 600, 400 )
            .Move( 700, 450 );
        var toolbar = s.App.State.Toolbar;

        Assert.True( s.App.ApplyDesktopAppearance( true, "#FF0000", true ) );
        s
            .Move( 800, 500 )
            .Release( );

        Assert.Single( s.Scene.Shapes );
        Assert.Equal( toolbar, s.App.State.Toolbar );
        var ui = s.App.State.Config.Ui;
        Assert.Equal( (true, "#FF0000", true), (ui.DesktopLight, ui.DesktopAccent, ui.DesktopReducedMotion) );
    }

    [Fact]
    public void TheSameAppearanceAgainChangesNothing( )
    {
        var s = Scenario.Start( Scenario.StillToolbar( ) );
        Assert.True( s.App.ApplyDesktopAppearance( false, "#3584E4", false ) );
        var config = s.App.State.Config;

        Assert.False( s.App.ApplyDesktopAppearance( false, "#3584E4", false ) );
        Assert.Same( config, s.App.State.Config );
    }
}
