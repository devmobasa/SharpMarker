using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class StatusBarLayoutTests
{
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void HiddenItemsDoNotChangeTheOptionalShedOrder( bool context )
    {
        var config = new AppConfig { Overlay = new( ) { ShowStatusTool = false, ShowStatusContextIndicators = context } };
        var s = Scenario.Start( config, size: new( 250, 600 ) )
            .Command( CommandNames.EnterPenMode )
            .Command( CommandNames.ToggleClickHighlights )
            .Command( CommandNames.ToggleToolbar );
        s.Advance( 6000 );
        var line = Assert.IsType<StatusVisual>( Node( s, TestNodeNames.Status ).Payload );
        Assert.DoesNotContain( line.Parts, part => part.Segment.Action is StatusAction.Tools or StatusAction.ClickHighlights or StatusAction.Toolbar );
        Assert.Contains( line.Parts, part => part.Segment.Action == StatusAction.Help );
        Assert.Contains( line.Parts, part => part.Segment.Action == StatusAction.Style );
    }

    [Fact]
    public void SelectionInfoUsesDocumentDimensionsAndCountAndCanBeHidden( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) ).Command( CommandNames.EnterRectangleMode )
            .Press( 200, 200 ).Move( 260, 240 ).Release( )
            .Press( 300, 200 ).Move( 340, 260 ).Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );
        var text = Assert.IsType<StatusVisual>( Node( s, TestNodeNames.Status ).Payload ).Text;
        Assert.StartsWith( "2 items: 140×60 px", text );
        s.App.Widgets.ToolbarPreference( "status-item:selection_info" );
        Assert.DoesNotContain( "2 items:", Assert.IsType<StatusVisual>( Node( s, TestNodeNames.Status ).Payload ).Text );
    }

    [Theory]
    [InlineData( BadgePosition.TopLeft )]
    [InlineData( BadgePosition.TopRight )]
    [InlineData( BadgePosition.BottomLeft )]
    [InlineData( BadgePosition.BottomRight )]
    public void NarrowStyledBarsKeepClearOfZoomAndTheFrozenChip( BadgePosition position )
    {
        var config = new AppConfig { Overlay = new( ) { StatusBarPosition = position, StatusBarFontSize = 24, StatusBarPadding = 16 } };
        var s = Scenario.Start( config, size: new( 400, 600 ) )
            .Command( CommandNames.EnterRedactionMode ).Command( CommandNames.RedactionBlur )
            .Press( 100, 200 ).Move( 180, 260 ).Release( );
        var pixels = new AssetId( new string( 'c', 64 ) );
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( pixels, true ), new byte[] { 1 } ) );
        s.Command( CommandNames.ZoomIn ).Advance( 6000 );
        var status = Node( s, TestNodeNames.Status ).Bounds;
        var neighbors = s.App.Build( ).Where( node => node.Key.Owner is TestNodeNames.ZoomPill or "zoom-pill:frozen" ).ToArray( );
        Assert.NotEmpty( neighbors );
        Assert.All( neighbors, node => Assert.Null( status.Intersect( node.Bounds ) ) );

        s.Command( CommandNames.ToggleZoomChip ).Advance( 6000 );
        var moved = Node( s, TestNodeNames.Status ).Bounds;
        Assert.Null( moved.Intersect( Node( s, "zoom-pill:frozen" ).Bounds ) );
        Assert.Contains( Assert.IsType<StatusVisual>( Node( s, TestNodeNames.Status ).Payload ).Parts,
            part => part.Segment.Label.StartsWith( "Zoom ", StringComparison.Ordinal ) );
    }

    [Fact]
    public void AnEmptyBarLeavesNoPillAndAllowsTheFloatingBadgeFallback( )
    {
        var options = new PresentationConfig( );
        foreach ( var item in StatusBarNames.Items )
        {
            options = item.Write( options, false );
        }

        var s = Scenario.Start( new( ) { Overlay = options } );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == TestNodeNames.Status );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "board-badge" );
        s
            .Command( CommandNames.ToggleZoomChip )
            .Command( CommandNames.ZoomIn );

        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        var pixels = new AssetId( new string( 'c', 64 ) );
        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( pixels, true ), new byte[] { 1 } ) );
        s.Advance( 6000 );
        Assert.StartsWith( "Zoom ", Assert.IsType<StatusVisual>( Node( s, TestNodeNames.Status ).Payload ).Text );
    }

    [Theory]
    [InlineData( BadgePosition.TopLeft )]
    [InlineData( BadgePosition.TopRight )]
    [InlineData( BadgePosition.BottomLeft )]
    [InlineData( BadgePosition.BottomRight )]
    public void DeliveryAndSavedFileControlsRemainClearOfEveryCornerOnANarrowOutput( BadgePosition position )
    {
        var s = Scenario.Start( new( ) { Overlay = new( ) { StatusBarPosition = position } }, size: new( 400, 600 ) )
            .Command( CommandNames.CaptureFileFull );
        var request = Assert.Single( s.Effects.OfType<CaptureScreen>( ) );
        s.Send( new AcquisitionFinished( 0, request.Operation ) );
        var nodes = s.App.Build( );
        var cancel = nodes.Single( node => node.Payload is WidgetVisual { Label: "Cancel" } );
        var delivery = nodes.Single( node => node.Key.Owner == cancel.Key.Owner && node.Payload is WidgetVisual { Kind: WidgetKinds.Panel } );
        Assert.Null( Node( s, TestNodeNames.Status ).Bounds.Intersect( delivery.Bounds ) );

        s.Complete( request, new OperationMessage( "Saved example.png", SavedPath: "/tmp/example.png" ) );
        Assert.Null( Node( s, TestNodeNames.Status ).Bounds.Intersect( Node( s, "saved" ).Bounds ) );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == TestNodeNames.ZoomPill );
    }

    [Fact]
    public void ReloadAppliesAuthoredStyleWhileKeepingAnUnrelatedRememberedItemChoice( )
    {
        var s = Scenario.Start( );
        s.App.Widgets.ToolbarPreference( "status-item:color" );
        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with
        {
            Overlay = config.Overlay with { StatusBarFontSize = 21, StatusBarPadding = 14, StatusBarBackground = "#335577" }
        } );
        var line = Assert.IsType<StatusVisual>( Node( s, TestNodeNames.Status ).Payload );
        Assert.Equal( 21, line.TextStyle.Size );
        Assert.Equal( 14, line.Padding );
        Assert.Equal( new Rgba( 51, 85, 119 ), line.Background );
        Assert.DoesNotContain( line.Segments, segment => segment.IsDot );
    }

    private static DisplayNode Node( Scenario s, string owner ) => s.App.Build( ).Single( node => node.Key.Owner == owner );
}
