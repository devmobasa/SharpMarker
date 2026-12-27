using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction.Input;
using Wayscriber.Interaction.Names;
using Wayscriber.Interaction.Presentation;
using Wayscriber.TestSupport;

namespace Wayscriber.Interaction.Tests;

public sealed class ScrollPassthroughTests
{
    private static readonly Point2 CanvasPoint = new( 500, 400 );

    private static Scenario CreateScenario( bool scrollPassthrough = true, string? toolCommand = null )
    {
        var config = new AppConfig
        {
            Passthrough = new( ) { ScrollPassthrough = scrollPassthrough }
        };

        var scenario = Scenario.Start( config );
        if ( toolCommand is not null )
        {
            scenario.Command( toolCommand );
        }

        scenario.App.PassthroughSupported = true;

        return scenario;
    }

    [Fact]
    public void DisabledOptionNeverClaimsPlainWheel( )
    {
        var s = CreateScenario( scrollPassthrough: false );

        Assert.False( s.App.ShouldTakePlainWheel( CanvasPoint, Modifiers.None ) );
        Assert.True( s.App.CanReplayWheelNow( ) );
    }

    [Fact]
    public void EnabledOptionClaimsIdlePlainWheelOverTransparentCanvas( )
    {
        var s = CreateScenario( );

        Assert.True( s.App.ShouldTakePlainWheel( CanvasPoint, Modifiers.None ) );
        Assert.True( s.App.CanReplayWheelNow( ) );
    }

    [Theory]
    [InlineData( Modifiers.Shift )]
    [InlineData( Modifiers.Ctrl )]
    [InlineData( Modifiers.Alt )]
    [InlineData( Modifiers.Super )]
    [InlineData( Modifiers.Ctrl | Modifiers.Shift )]
    [InlineData( Modifiers.Ctrl | Modifiers.Alt )]
    public void ModifiedWheelNeverClaimsDesktopReplay( Modifiers mods )
    {
        var s = CreateScenario( );

        Assert.False( s.App.ShouldTakePlainWheel( CanvasPoint, mods ) );
    }

    [Fact]
    public void HeldTabPreventsDesktopReplay( )
    {
        var s = CreateScenario( );
        s.Send( new HeldTabChanged( s.App.State.Clock.Timestamp, true ) );

        Assert.False( s.App.ShouldTakePlainWheel( CanvasPoint, Modifiers.None ) );
    }

    [Fact]
    public void MidStrokeClaimsPlainWheelButDisablesReplay( )
    {
        var s = CreateScenario( );
        s.Press( CanvasPoint.X, CanvasPoint.Y );

        Assert.True( s.App.ShouldTakePlainWheel( CanvasPoint, Modifiers.None ) );
        Assert.False( s.App.CanReplayWheelNow( ) );
    }

    [Fact]
    public void OpaqueBoardPreventsDesktopReplay( )
    {
        var s = CreateScenario( );
        s.Command( CommandNames.ToggleWhiteboard );

        Assert.False( s.App.ShouldTakePlainWheel( CanvasPoint, Modifiers.None ) );
    }

    [Fact]
    public void FrozenDesktopPreventsDesktopReplay( )
    {
        var s = CreateScenario( );
        s.App.State.Viewport = s.App.State.Viewport with { Frozen = new FrozenBackground( new( new string( 'f', 64 ) ), true ) };

        Assert.False( s.App.ShouldTakePlainWheel( CanvasPoint, Modifiers.None ) );
    }

    [Fact]
    public void ZoomedViewportPreventsDesktopReplay( )
    {
        var s = CreateScenario( );
        s.App.State.Viewport = s.App.State.Viewport.ZoomAt( 1.5f, CanvasPoint );

        Assert.False( s.App.ShouldTakePlainWheel( CanvasPoint, Modifiers.None ) );
    }

    [Fact]
    public void ClickThroughPassthroughPreventsDesktopReplay( )
    {
        var s = CreateScenario( );
        s.Command( CommandNames.TogglePassthrough );

        Assert.True( s.App.Passthrough );
        Assert.False( s.App.ShouldTakePlainWheel( CanvasPoint, Modifiers.None ) );
    }

    [Theory]
    [InlineData( CommandNames.ToggleHelp )]
    [InlineData( CommandNames.OpenCommandPalette )]
    public void OpenModalPreventsDesktopReplay( string command )
    {
        var s = CreateScenario( );
        s.Command( command );

        Assert.False( s.App.ShouldTakePlainWheel( CanvasPoint, Modifiers.None ) );
    }

    [Fact]
    public void PointerOverToolbarPreventsDesktopReplay( )
    {
        var s = CreateScenario( );
        var toolbar = s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.ToolbarGrip )
            .Bounds.Center;

        Assert.False( s.App.ShouldTakePlainWheel( toolbar, Modifiers.None ) );
    }

    [Fact]
    public void SpotlightModePreventsDesktopReplay( )
    {
        var s = CreateScenario( );
        s.Command( CommandNames.ToggleSpotlight );

        Assert.Equal( PresentationMode.Spotlight, s.App.PresentationMode );
        Assert.False( s.App.ShouldTakePlainWheel( CanvasPoint, Modifiers.None ) );
    }

    [Theory]
    [InlineData( CommandNames.EnterTextMode )]
    [InlineData( CommandNames.EnterRedactionMode )]
    public void PlainWheelOverTextOrRedactionStillClaimsDesktopReplay( string toolCommand )
    {
        var s = CreateScenario( toolCommand: toolCommand );

        Assert.True( s.App.ShouldTakePlainWheel( CanvasPoint, Modifiers.None ) );
        Assert.False( s.App.ShouldTakePlainWheel( CanvasPoint, Modifiers.Shift ) );
        Assert.False( s.App.ShouldTakePlainWheel( CanvasPoint, Modifiers.Alt ) );
    }

    [Fact]
    public void PlainWheelOverHighlightModeStillClaimsDesktopReplay( )
    {
        var s = CreateScenario( );
        s.Command( CommandNames.ToggleHighlightPointer );

        Assert.Equal( PresentationMode.Highlight, s.App.PresentationMode );
        Assert.True( s.App.ShouldTakePlainWheel( CanvasPoint, Modifiers.None ) );
        Assert.False( s.App.ShouldTakePlainWheel( CanvasPoint, Modifiers.Alt ) );
    }
}
