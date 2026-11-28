using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A stroke's press and release change what a few toolbar controls show, such as Undo, which cancels the stroke while it is drawn, and the
/// region screenshot, which waits for it. Only those controls get new nodes; the others, and the islands behind them, keep theirs, so the
/// toolbar is not laid down again for every stroke.
/// </summary>
public sealed class ToolbarRefreshTests
{
    [Fact]
    public void AStrokesPressAndReleaseReplaceOnlyTheNodesOfTheControlsTheyChange( )
    {
        var s = Scenario.Start( Scenario.StillToolbar( ) );
        var idle = Nodes( s );
        s
            .Press( 300, 300 )
            .Move( 320, 310 );

        var drawing = Nodes( s );
        s.Release( );
        var drawn = Nodes( s );

        Assert.True( idle.Count > 30, $"{idle.Count} toolbar nodes" );
        Assert.Equal( [CommandIds.EditUndo, CommandIds.ShareCaptureClipboardRegion], Replaced( idle, drawing ) );
        Assert.Equal( [CommandIds.ShareCaptureClipboardRegion], Replaced( drawing, drawn ) );
        Assert.Single( s.Scene.Shapes );
    }

    [Fact]
    public void AControlWhoseAvailabilityChangesShowsIt( )
    {
        var s = Scenario.Start( Scenario.StillToolbar( ) );
        Assert.False( Enabled( s, CommandIds.EditUndo ) );
        s
            .Press( 300, 300 )
            .Move( 320, 310 );

        Assert.True( Enabled( s, CommandIds.EditUndo ) );
        Assert.False( Enabled( s, CommandIds.ShareCaptureClipboardRegion ) );
        s.Release( );
        Assert.True( Enabled( s, CommandIds.EditUndo ) );
        Assert.True( Enabled( s, CommandIds.ShareCaptureClipboardRegion ) );
    }

    private static Dictionary<string, DisplayNode> Nodes( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner.StartsWith( TestNodeNames.Toolbar + ":", StringComparison.Ordinal ) )
        .ToDictionary( node => node.Key.Owner[(TestNodeNames.Toolbar.Length + 1)..] );

    /// <summary>The toolbar controls whose node is not the one before, in the toolbar's order.</summary>
    private static string[] Replaced( Dictionary<string, DisplayNode> before, Dictionary<string, DisplayNode> after ) =>
    [
        .. after
            .Where( pair => !before.TryGetValue( pair.Key, out var node ) || !ReferenceEquals( node, pair.Value ) )
            .Select( pair => pair.Key )
    ];

    private static bool Enabled( Scenario s, string id ) => Assert.IsType<WidgetVisual>( Nodes( s )[id].Payload ).Enabled;
}
