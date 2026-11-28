using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ShapeDragWheelGuardTests
{
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void PresenterToolLockKeepsCtrlShiftWheelOnTextSize( bool hints )
    {
        var config = new AppConfig
        {
            Drawing = new( ) { DragToolHints = hints },
            Overlay = new( ) { PresenterToolBehavior = PresenterToolBehavior.LaserLocked }
        };

        var s = Scenario
            .StartCanvas( config )
            .Command( CommandNames.TogglePresenterMode );

        s
            .Move( 300, 300, Modifiers.Ctrl | Modifiers.Shift )
            .Scroll( 1, Modifiers.Ctrl | Modifiers.Shift );

        Assert.True( s.App.State.PresenterToolLocked );
        Assert.Equal( 6, s.Session.Tools.StyleFor( Tool.Pen ).Width );
        Assert.Equal( 22.45f, s.Session.Tools.Text.Size, 3 );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void HintVisibilityDoesNotChangeCtrlShiftWheelForAnAvailableDrag( bool hints )
    {
        var config = new AppConfig { Drawing = new( ) { DragToolHints = hints } };
        var s = Scenario
            .StartCanvas( config )
            .Move( 300, 300, Modifiers.Ctrl | Modifiers.Shift );

        s.Scroll( 1, Modifiers.Ctrl | Modifiers.Shift );

        Assert.Equal( 7, s.Session.Tools.StyleFor( Tool.Pen ).Width );
        Assert.Equal( 20, s.Session.Tools.Text.Size );
    }
}
