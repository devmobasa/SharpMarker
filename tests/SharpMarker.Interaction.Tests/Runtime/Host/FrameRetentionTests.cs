using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A frame in which nothing it shows changed draws the nodes of the frame before: the document's node, the selection's frame and handles,
/// a stroke's ink between motions, the input HUD's steady chips and the drag-tool badge. Each is made again once what it shows changes.
/// </summary>
public sealed class FrameRetentionTests
{
    [Fact]
    public void TheDocumentAndASelectionsFrameAndHandlesKeepTheirNodes( )
    {
        var s = GestureBoundaryAllocationTests
            .Start( 3, 1 )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectNextObject );

        var first = Owned( s, "document", "selection", "selection-frame" );
        var second = Owned( s, "document", "selection", "selection-frame" );
        Assert.True( first.Length > 2, $"{first.Length} nodes" );
        AssertSame( first, second );

        s.Command( CommandNames.NudgeSelectionRight );
        var nudged = Owned( s, "document", "selection", "selection-frame" );
        Assert.All( nudged, node => Assert.DoesNotContain( first, earlier => ReferenceEquals( earlier, node ) ) );
    }

    [Fact]
    public void AStrokesInkKeepsItsNodeBetweenMotions( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ) )
            .Press( 300, 300 )
            .Move( 320, 310 )
            .Move( 340, 320 );

        var ink = Ink( s );
        Assert.Same( ink, Ink( s ) );
        s.Move( 360, 330 );
        Assert.NotSame( ink, Ink( s ) );
    }

    [Fact]
    public void SteadyHudChipsKeepTheirNodesAndFadingOnesDoNot( )
    {
        var config = Scenario.StillToolbar( ) with { InputHud = new( ) { Enabled = true, DisplayMs = 1_000, FadeMs = 500, ShowMouse = false } };
        var s = Scenario
            .Start( config )
            .Key( TestKeys.CtrlZ );

        var chips = Owned( s, "input-hud" );
        Assert.NotEmpty( chips );
        AssertSame( chips, Owned( s, "input-hud" ) );

        s.Wait( 1_200 );
        var fading = Owned( s, "input-hud" );
        Assert.NotSame( chips[0], fading[0] );
        s.Wait( 100 );
        Assert.NotSame( fading[0], Owned( s, "input-hud" )[0] );
    }

    [Fact]
    public void TheDragToolBadgeKeepsItsNodeWhileItStays( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ), size: new( 1280, 800 ) )
            .Move( 600, 450, Modifiers.Ctrl | Modifiers.Shift );

        var badge = Assert.Single( Owned( s, "drag-tool:badge" ) );
        Assert.Same( badge, Assert.Single( Owned( s, "drag-tool:badge" ) ) );
        s.Move( 620, 450, Modifiers.Ctrl | Modifiers.Shift );
        Assert.NotSame( badge, Assert.Single( Owned( s, "drag-tool:badge" ) ) );
    }

    private static DisplayNode[] Owned( Scenario s, params string[] owners ) =>
    [
        .. s
            .App.Build( )
            .Where( node => owners.Any( owner => node.Key.Owner == owner || node.Key.Owner.StartsWith( owner + ":", StringComparison.Ordinal ) ) )
    ];

    private static DisplayNode Ink( Scenario s ) => s
        .App.Build( )
        .Single( node => node.Payload is InkVisual );

    private static void AssertSame( DisplayNode[] expected, DisplayNode[] actual )
    {
        Assert.Equal( expected.Length, actual.Length );
        for ( var index = 0; index < expected.Length; index++ )
        {
            Assert.Same( expected[index], actual[index] );
        }
    }
}
