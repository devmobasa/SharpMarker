using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PresetSlotToolbarTests
{
    private const string SaveStyle = "toolbar:save-style";

    [Theory]
    [InlineData( false, "Save this style" )]
    [InlineData( true, "保存此样式" )]
    public void OneButtonStandsForTheSlotsUntilTheFirstStyleIsSaved( bool chinese, string label )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ), uiText: chinese ? UiText.SimplifiedChinese : UiText.English );
        Assert.Equal( label, Visual( s, SaveStyle ).Label );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is WidgetVisual { Look: WidgetLook.PresetSlot } );

        Click( s, SaveStyle );

        Assert.Equal( "tool.pen", Visual( s, "toolbar:slot:1" ).IconKey );
        Assert.Equal( 5, s.App.Build( ).Count( node => node.Payload is WidgetVisual { Look: WidgetLook.PresetSlot } ) );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == SaveStyle );

        s.Command( PresetSlotCommands.Clear( 1 ) );
        Assert.Equal( label, Visual( s, SaveStyle ).Label );
    }

    [Fact]
    public void ARightClickOnTheButtonOffersEverySlot( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );

        Click( s, SaveStyle, MouseButton.Right );
        Click( s, "toolbar-popup:slot:3" );
        Click( s, "toolbar-popup:slot-save" );

        Assert.NotNull( s.App.State.StyleLibrary.PresetSlots[2] );
        Assert.Null( s.App.State.StyleLibrary.PresetSlots[0] );
    }

    [Fact]
    public void SlotsShowTheirNumberIconAndSwatchAndClicksSaveOrApply( )
    {
        var s = WithLastSlot( );
        for ( var number = 1; number < 5; number++ )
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
        Assert.Equal( 2, s.Effects.OfType<SaveStyleLibrary>( ).Count( ) );

        s.Command( CommandNames.EnterRectangleMode );
        Click( s, "toolbar:slot:2" );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.True( Visual( s, "toolbar:slot:2" ).Checked );
        Assert.Equal( 2, s.Effects.OfType<SaveStyleLibrary>( ).Count( ) );
    }

    [Fact]
    public void TooltipsDescribeEmptyAndSavedSlotsAndNameTheBindings( )
    {
        var s = WithLastSlot( );
        Hover( s, "toolbar:slot:2" );
        Assert.Equal( "Preset 2 is empty — click or Shift+2 saves the current tool here", Visual( s, "toolbar:tooltip" ).Label );

        s.Command( PresetSlotCommands.Save( 2 ) );
        Hover( s, "toolbar:slot:2" );
        Assert.Equal( "Pen · #FF4040 · 6 px · 2 applies · Shift+2 saves · Ctrl+2 clears", Visual( s, "toolbar:tooltip" ).Label );
    }

    [Fact]
    public void RightClickOffersOverwriteAndClearAndBothActionsPersist( )
    {
        var s = WithLastSlot( )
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
        Assert.Equal( 4, s.Effects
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
        Assert.DoesNotContain( nodes, node => node.Key.Owner == SaveStyle );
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
        var empty = Scenario.Start( size: new( 1920, 1080 ) );
        var filled = WithLastSlot( );

        empty.App.ConfigureToolbar( empty.App.State.Toolbar with { Presets = false } );
        filled.App.ConfigureToolbar( filled.App.State.Toolbar with { Presets = false } );

        Assert.DoesNotContain( empty.App.Build( ), node => node.Key.Owner == SaveStyle );
        Assert.DoesNotContain( filled.App.Build( ), node => node.Payload is WidgetVisual { Look: WidgetLook.PresetSlot } );
    }

    [Fact]
    public void TabShiftTabEnterAndSpaceReachAndActivateTheSlots( )
    {
        var s = WithLastSlot( );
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
        Assert.Equal( 2, s.Effects.OfType<SaveStyleLibrary>( ).Count( ) );
    }

    /// <summary>A toolbar whose fifth slot is saved, so that it shows all five.</summary>
    private static Scenario WithLastSlot( ) => Scenario
        .Start( size: new( 1920, 1080 ) )
        .Command( PresetSlotCommands.Save( 5 ) );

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
