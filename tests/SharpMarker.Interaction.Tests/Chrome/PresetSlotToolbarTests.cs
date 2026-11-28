using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PresetSlotToolbarTests
{
    [Fact]
    public void SlotsShowTheirNumberIconAndSwatchAndClicksSaveOrApply( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        for ( var number = 1; number <= 5; number++ )
        {
            var empty = Visual( s, "toolbar:slot:" + number );
            Assert.Equal( number.ToString( ), empty.Label );
            Assert.Equal( WidgetLook.PresetSlot, empty.Look );
            Assert.Null( empty.IconKey );
            Assert.Null( empty.Color );
            Assert.False( empty.Checked );
        }

        Click( s, "toolbar:slot:2" );
        var saved = Visual( s, "toolbar:slot:2" );
        Assert.Equal( "tool.pen", saved.IconKey );
        Assert.Equal( new Rgba( 255, 64, 64 ), saved.Color );
        Assert.True( saved.Checked );
        Assert.Single( s.Effects.OfType<SaveStyleLibrary>( ) );

        s.Command( CommandNames.EnterRectangleMode );
        Click( s, "toolbar:slot:2" );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.True( Visual( s, "toolbar:slot:2" ).Checked );
        Assert.Single( s.Effects.OfType<SaveStyleLibrary>( ) );
    }

    [Fact]
    public void TooltipsDescribeEmptyAndSavedSlotsAndNameTheBindings( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        Hover( s, "toolbar:slot:2" );
        Assert.Equal( "Preset 2 is empty — click or Shift+2 saves the current tool here", Visual( s, "toolbar:tooltip" ).Label );

        s.Command( PresetSlotCommands.Save( 2 ) );
        Hover( s, "toolbar:slot:2" );
        Assert.Equal( "Pen · #FF4040 · 6 px · 2 applies · Shift+2 saves · Ctrl+2 clears", Visual( s, "toolbar:tooltip" ).Label );
    }

    [Fact]
    public void RightClickOffersOverwriteAndClearAndBothActionsPersist( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( PresetSlotCommands.Save( 4 ) )
            .Command( CommandNames.EnterRectangleMode );

        Hover( s, "toolbar:slot:4" );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "toolbar:tooltip" );
        Click( s, "toolbar:slot:4", MouseButton.Right );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "toolbar:tooltip" );
        Assert.Equal( "Save current tool here", Visual( s, "toolbar-popup:slot-save" ).Label );
        Assert.Equal( "Clear", Visual( s, "toolbar-popup:slot-clear" ).Label );
        Click( s, "toolbar-popup:slot-save" );
        Assert.Equal( Tool.Rectangle, s.App.State.StyleLibrary.PresetSlots[3]!.Tool );
        Assert.True( Visual( s, "toolbar:slot:4" ).Checked );
        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, s.Surfaces );

        Click( s, "toolbar:slot:4", MouseButton.Right );
        Click( s, "toolbar-popup:slot-clear" );
        Assert.Null( s.App.State.StyleLibrary.PresetSlots[3] );
        Assert.Null( Visual( s, "toolbar:slot:4" ).IconKey );
        Assert.False( Visual( s, "toolbar:slot:4" ).Checked );
        Assert.Equal( 3, s.Effects
            .OfType<SaveStyleLibrary>( )
            .Count( ) );
    }

    [Theory]
    [InlineData( 800 )]
    [InlineData( 460 )]
    [InlineData( 240 )]
    public void NarrowOutputsDropTheWholeStripAndKeepSlotActionsInMore( int width )
    {
        var s = Scenario.Start( size: new( width, 600 ) );
        var nodes = s.App.Build( );
        Assert.DoesNotContain( nodes, node => node.Payload is WidgetVisual { Look: WidgetLook.PresetSlot } );
        Assert.Contains( nodes, node => node.Key.Owner == "toolbar:overflow" );
        Assert.Contains( nodes, node => node.Key.Owner == TestNodeNames.ToolbarPen );
        Assert.All( nodes.Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) ),
            node => Assert.InRange( node.Bounds.Right, 0, width ) );

        s.App.OpenToolbarMenu( "presets", new( 0, 100, 32, 132 ) );
        Click( s, "toolbar-popup:slot:1" );
        Click( s, "toolbar-popup:slot-save" );
        Assert.NotNull( s.App.State.StyleLibrary.PresetSlots[0] );
    }

    [Fact]
    public void ThePresetsSettingHidesAllFiveSlots( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        s.App.ConfigureToolbar( s.App.State.Toolbar with { Presets = false } );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is WidgetVisual { Look: WidgetLook.PresetSlot } );
    }

    [Fact]
    public void TabShiftTabEnterAndSpaceReachAndActivateTheSlots( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        s.Command( CommandNames.FocusToolbar );
        var buttons = s
            .App.Build( )
            .Count( node => node.Payload is WidgetVisual );

        for ( var index = 0; index < buttons && !Visual( s, "toolbar:slot:2" ).Focused; index++ )
        {
            s.Key( TestKeys.Tab );
        }

        Assert.True( Visual( s, "toolbar:slot:2" ).Focused );
        s.Key( TestKeys.Enter );
        Assert.NotNull( s.App.State.StyleLibrary.PresetSlots[1] );

        s.Key( TestKeys.Tab );
        Assert.True( Visual( s, "toolbar:slot:3" ).Focused );
        s.Key( TestKeys.ShiftTab );
        Assert.True( Visual( s, "toolbar:slot:2" ).Focused );
        s.Key( TestKeys.Space );
        Assert.Contains( "Preset 2: Pen", s.App.State.Notices.Text );
        Assert.Single( s.Effects.OfType<SaveStyleLibrary>( ) );
    }

    private static WidgetVisual Visual( Scenario s, string owner ) => Assert.IsType<WidgetVisual>( Node( s, owner ).Payload );

    private static DisplayNode Node( Scenario s, string owner ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == owner );

    private static void Click( Scenario s, string owner, MouseButton button = MouseButton.Left )
    {
        var point = Node( s, owner ).Bounds.Center;
        s
            .Press( point.X, point.Y, button: button )
            .Release( button: button );
    }

    private static void Hover( Scenario s, string owner )
    {
        var point = Node( s, owner ).Bounds.Center;
        s
            .Move( point.X, point.Y )
            .Advance( 300 );
    }
}
