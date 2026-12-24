using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PropertiesInteractionTests
{
    [Theory]
    [InlineData( CommandNames.ToggleHighlightPointer )]
    [InlineData( CommandNames.ToggleSpotlight )]
    public void PropertiesThicknessDragStillEditsTheSelectionWithAPresentationPointer( string pointer )
    {
        var s = Selected( )
            .Command( pointer )
            .Press( 300, 230, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Assert.Equal( pointer == CommandNames.ToggleSpotlight ? PresentationMode.Spotlight : PresentationMode.Highlight, s.App.PresentationMode );
        var before = Assert.Single( s.Scene.Shapes ).Style.Width;
        var track = Slider.Track( Node( s, "properties:width" ).Bounds, inline: true );

        s.Press( track.Center.X, track.Top ).Move( track.Right, track.Top ).Release( );

        Assert.True( Assert.Single( s.Scene.Shapes ).Style.Width > before );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
    }

    [Fact]
    public void PropertiesControlsReserveTheScrollbarGutterOnANarrowViewport( )
    {
        var scenario = Scenario
            .Start( size: new( 400, 600 ) )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 100, 200 )
            .Move( 200, 250 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.OpenSelectionProperties );

        var nodes = scenario.App.Build( );
        var gutter = Assert.Single( nodes, node => node.Key.Owner == "properties:scroll" ).Bounds.Left;

        var controls = nodes
            .Where( node => node.Key.Owner.StartsWith( "properties:", StringComparison.Ordinal ) &&
                            node.Payload is WidgetVisual { Kind: WidgetKind.Slider or WidgetKind.Swatch } )
            .ToArray( );

        Assert.NotEmpty( controls );
        Assert.All( controls, node => Assert.True( node.Bounds.Right <= gutter - 3, $"{node.Key}: overlaps scrollbar" ) );
    }

    private static Scenario Selected( ) => Scenario
        .Start( )
        .Command( CommandNames.EnterRectangleMode )
        .Press( 300, 200 )
        .Move( 420, 300 )
        .Release( )
        .Command( CommandNames.EnterSelectMode )
        .Command( CommandNames.SelectAllObjects );

    private static DisplayNode Node( Scenario s, string owner ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == owner );

    [Fact]
    public void LockedPropertiesAreDisabledButUnlockRemainsAvailable( )
    {
        // Tall enough to show every Properties row without scrolling.
        var s = Scenario
            .Start( size: new( 800, 1000 ) )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 300, 200 )
            .Move( 420, 300 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.LockSelection )
            .Command( CommandNames.OpenSelectionProperties );

        Assert.False( (( WidgetVisual ) Node( s, "properties:width" )
            .Payload).Enabled );

        // Lock and Unlock are one toggle that shows the state; it stays available to unlock.
        var toggle = Node( s, "properties:lock" );
        Assert.True( toggle.Payload is WidgetVisual { Label: "Locked", Checked: true, Enabled: true } );
        s
            .Press( toggle.Bounds.Center.X, toggle.Bounds.Center.Y )
            .Release( );

        Assert.False( s.Scene.Shapes[0].Locked );
        Assert.True( (( WidgetVisual ) Node( s, "properties:width" )
            .Payload).Enabled );
    }

    [Fact]
    public void FillPickerChangesFillAndKeepsStrokeInOneUndoStep( )
    {
        var s = Selected( )
            .Command( CommandNames.OpenSelectionProperties );

        var stroke = s.Scene.Shapes[0].Style.Stroke;
        var before = s.UndoCount;
        var fill = Node( s, "properties:fill" );
        s
            .Press( fill.Bounds.Center.X, fill.Bounds.Center.Y )
            .Release( );

        Assert.Contains( TestSurfaceNames.Picker, s.Surfaces );
        s
            .Text( "#123456" )
            .Key( TestKeys.Enter );

        Assert.Equal( new Rgba( 18, 52, 86 ), s.Scene.Shapes[0].Style.Fill );
        Assert.Equal( stroke, s.Scene.Shapes[0].Style.Stroke );
        Assert.Equal( before + 1, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Null( s.Scene.Shapes[0].Style.Fill );
    }

    [Fact]
    public void PropertiesCanRemoveFillAndUndoRestoresIt( )
    {
        var s = Selected( )
            .Command( CommandNames.SetSelectionFill, "#123456" )
            .Command( CommandNames.OpenSelectionProperties );

        var before = s.UndoCount;
        var remove = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual { Label: "Remove fill" } );

        s
            .Press( remove.Bounds.Center.X, remove.Bounds.Center.Y )
            .Release( );

        Assert.Null( s.Scene.Shapes[0].Style.Fill );
        Assert.Equal( before + 1, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Equal( new Rgba( 18, 52, 86 ), s.Scene.Shapes[0].Style.Fill );
    }

    [Fact]
    public void PropertiesUseConfiguredSliderLimitsAndTheRightClickAnchor( )
    {
        var s = Scenario
            .Start( new AppConfig { Drawing = new( ) { MinThickness = 2, MaxThickness = 12 } } )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 200, 200 )
            .Move( 300, 250 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Press( 220, 220 )
            .Release( )
            .Press( 250, 250, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        var panel = s
            .App.Build( )
            .Single( node => node.Key.Owner == "properties:panel" );

        var width = s
            .App.Build( )
            .Single( node => node.Key.Owner == "properties:width" );

        Assert.Equal( 250, panel.Bounds.Left );
        Assert.Equal( 258, width.Bounds.Left );
        var visual = Assert.IsType<WidgetVisual>( width.Payload ).Slider!;

        Assert.Equal( 2, visual.Minimum );
        Assert.Equal( 12, visual.Maximum );
    }
}
