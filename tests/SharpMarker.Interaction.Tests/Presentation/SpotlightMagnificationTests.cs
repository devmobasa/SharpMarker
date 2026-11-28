using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class SpotlightMagnificationTests
{
    [Fact]
    public void TouchpadScrollingStepsOncePerWholeNotch( )
    {
        var s = Spotlight( );
        for ( var part = 0; part < 4; part++ )
        {
            s.Scroll( 0.2f, source: ScrollSource.Finger );
        }

        Assert.Equal( 1, Visual( s ).Magnification );
        s.Scroll( 0.2f, source: ScrollSource.Finger );
        Assert.Equal( 1.25f, Visual( s ).Magnification );
        s.Scroll( 2, source: ScrollSource.Wheel );
        Assert.Equal( 1.75f, Visual( s ).Magnification );
    }

    [Fact]
    public void CommandsAndCanvasWheelAdjustTheReadoutWithoutEditingTheDocument( )
    {
        var s = Spotlight( );
        var before = s.Session;
        s.Command( CommandNames.IncreaseSpotlightMagnification );
        Assert.Equal( 1.25f, Visual( s ).Magnification );
        s.Scroll( 1 );
        Assert.Equal( 1.5f, Visual( s ).Magnification );
        s.Command( CommandNames.DecreaseSpotlightMagnification );
        Assert.Equal( 1.25f, Visual( s ).Magnification );
        s.Scroll( -1 );
        Assert.Equal( 1, Visual( s ).Magnification );
        Assert.Same( before, s.Session );
        var status = Status( s );
        Assert.Contains( status.Segments, segment => segment.Action == StatusAction.SpotlightMagnification && segment.Label == "1×" );
        foreach ( var name in new[] { CommandNames.IncreaseSpotlightMagnification, CommandNames.DecreaseSpotlightMagnification } )
        {
            var command = s.App.Commands.Get( name );
            Assert.Empty( command.Specification.DefaultBindings );
            Assert.True( command.Specification.Exposure.HasFlag( CommandVisibility.Palette ) );
        }
    }

    [Fact]
    public void ReloadAppliesAuthoredChangesAndKeepsUnrelatedRuntimeAdjustments( )
    {
        var config = new AppConfig { Overlay = new( ) { SpotlightMagnification = 2, SpotlightFeather = 0.35f, SpotlightDimOpacity = 0.8f } };
        var s = Spotlight( config );
        Assert.Equal( 2, Visual( s ).Magnification );
        Assert.Equal( 0.35f, Visual( s ).Feather );
        Assert.Equal( 0.8f, Visual( s ).Opacity );
        s.Scroll( 1 );
        s.App.ApplyConfiguration( config with { Drawing = config.Drawing with { FontSize = 30 } } );
        Assert.Equal( 2.25f, Visual( s ).Magnification );
        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { SpotlightMagnification = 3 } } );
        Assert.Equal( 3, Visual( s ).Magnification );
    }

    [Fact]
    public void UnavailableSourceWarnsOnceUntilAvailabilityChangesAndAgainForAnAdjustment( )
    {
        var s = Spotlight( );
        s.Command( CommandNames.IncreaseSpotlightMagnification );
        Assert.Equal( "Freeze the screen to preview spotlight magnification.", Status( s ).Notice );
        s.Advance( 6100 );
        Assert.Null( Status( s ).Notice );
        Assert.Contains( Status( s ).Segments, segment => segment.Label == "1.25× (freeze to preview)" );
        s.Move( 410, 310 );
        Assert.Null( Status( s ).Notice );
        s.Command( CommandNames.ToggleWhiteboard );
        Assert.Equal( 1.25f, Visual( s ).Magnification );
        s.Command( CommandNames.ReturnToTransparent );
        Assert.Equal( "Freeze the screen to preview spotlight magnification.", Status( s ).Notice );
        s.Advance( 6100 );
        Assert.Null( Status( s ).Notice );
        s.Scroll( 1 );
        Assert.Equal( "Freeze the screen to preview spotlight magnification.", Status( s ).Notice );
    }

    [Fact]
    public void TheToolbarSliderSupportsWheelTypingKeyboardAndCancelablePreview( )
    {
        var s = Spotlight( );
        var slider = SliderNode( s );
        var entry = Slider.CompactEntry( slider.Bounds ).Center;
        s.Move( entry.X, entry.Y ).Scroll( 1 );
        Assert.Equal( 1.25f, Visual( s ).Magnification );
        s.Press( entry.X, entry.Y ).Release( ).Key( TestKeys.Digit2, text: "2" ).Key( TestKeys.Enter );
        Assert.Equal( 2, Visual( s ).Magnification );
        s.Command( CommandNames.FocusToolbar ).Key( TestKeys.End ).Key( TestKeys.ArrowRight );
        Assert.Equal( 2.25f, Visual( s ).Magnification );
        s.Key( TestKeys.Tab ).Key( TestKeys.ShiftTab ).Key( TestKeys.Space ).Text( "2.5" ).Key( TestKeys.Enter );
        Assert.Equal( 2.5f, Visual( s ).Magnification );
        var preview = s.App.BeginStyleEdit( StyleTarget.Spotlight );
        Assert.NotNull( preview );
        Assert.True( preview.Preview( "spotlight-magnification", new PropertyValue.Number( 3 ) ) );
        Assert.Equal( 3, Visual( s ).Magnification );
        preview.Cancel( );
        Assert.Equal( 2.5f, Visual( s ).Magnification );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void ClickingTheStatusValueOpensTheMagnificationControl( )
    {
        var s = Spotlight( );
        var part = Status( s ).Parts.Single( part => part.Segment.Action == StatusAction.SpotlightMagnification );
        s.Press( part.Hit.Center.X, part.Hit.Center.Y ).Release( );
        Assert.Contains( TestSurfaceNames.ToolbarPopup, s.Surfaces );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "toolbar-popup:spotlight-magnification" );
    }

    [Fact]
    public void AHiddenPresentationDoesNotConsumeTheUnavailableNotice( )
    {
        var s = Spotlight( );
        s.Command( CommandNames.OpenConfigurator );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is PresentationVisual );
        s.App.ApplyConfiguration( new( ) { Overlay = new( ) { SpotlightMagnification = 2 } } );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is PresentationVisual );
        Assert.DoesNotContain( "Freeze the screen", s.App.State.Notices.Text ?? "", StringComparison.Ordinal );
        s.Key( TestKeys.Escape );
        var request = Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) );
        s.Complete( request, new OperationMessage( "Canceled" ) );
        Assert.Equal( "Freeze the screen to preview spotlight magnification.", Status( s ).Notice );
    }

    private static Scenario Spotlight( AppConfig? config = null ) => Scenario.Start( config, size: new( 1280, 800 ) )
        .Move( 400, 300 )
        .Command( CommandNames.ToggleSpotlight );

    private static PresentationVisual Visual( Scenario s ) => s.App.Build( ).Select( node => node.Payload ).OfType<PresentationVisual>( ).Single( );

    private static StatusVisual Status( Scenario s ) => s.App.Build( ).Select( node => node.Payload ).OfType<StatusVisual>( ).Single( );

    private static DisplayNode SliderNode( Scenario s ) => s.App.Build( ).Single( node => node.Key.Owner == "toolbar:spotlight-magnification" );
}
