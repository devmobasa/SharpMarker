using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class BoardsPanelTests
{
    private const string ClosingPicture = "chrome-closing";

    /// <summary>
    /// The panel's picture fades out where it closed, and then goes: while it stayed, it counted as a panel holding the toolbar, so the toolbar
    /// no longer followed the pointer to another monitor.
    /// </summary>
    [Fact]
    public void TheClosedPanelsPictureGoesOnceItHasFadedAndHoldsTheToolbarNoLonger( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ) )
            .Command( CommandNames.ToggleSceneList );

        s.App.Build( );
        s.Key( TestKeys.Escape );

        Assert.Contains( ClosingPicture, s.Surfaces );
        Assert.False( s.App.CanFollowPointer );

        s.Advance( 150 );

        Assert.DoesNotContain( ClosingPicture, s.Surfaces );
        Assert.True( s.App.CanFollowPointer );
    }
}
