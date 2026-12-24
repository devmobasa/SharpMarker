using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Which surfaces a hide and a page change close, and which ones serve drawing in passthrough.</summary>
public sealed class SurfaceLifetimeTests
{
    private const string Export = "export";

    private const string Find = "find-text";

    private static readonly string[] Permanent =
    [
        "board-badge",
        "canvas",
        "input-hud",
        "passthrough-chip",
        "playback-guard",
        "presenter-timer",
        "status-bar",
        "toolbar",
        "tour",
        "zoom-pill"
    ];

    [Fact]
    public void AHideClosesEverythingButTheSurfacesOfTheStart( )
    {
        var s = Scenario.Start( );
        Assert.Equal( Permanent, Sorted( s ) );

        s.Command( CommandNames.ToggleSceneList );
        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );

        s.App.Suspend( );

        Assert.Equal( Permanent, Sorted( s ) );
    }

    [Theory]
    [InlineData( CommandNames.ToggleSceneList, TestSurfaceNames.Boards )]
    [InlineData( CommandNames.FindText, Find )]
    [InlineData( CommandNames.SaveCanvasPng, Export )]
    public void ThePanelsOfThePagesFindAndAnExportStayOverAPageChange( string command, string surface )
    {
        var s = OnTheFirstOfTwoPages( )
            .Command( command );

        Assert.Contains( surface, s.Surfaces );

        ChangePage( s );

        Assert.Contains( surface, s.Surfaces );
    }

    [Fact]
    public void AContextMenuClosesOnAPageChange( )
    {
        var s = OnTheFirstOfTwoPages( )
            .Press( 400, 300, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Assert.Contains( TestSurfaceNames.Menu, s.Surfaces );

        ChangePage( s );

        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );
    }

    [Theory]
    [InlineData( CommandNames.ToggleRadialMenu, TestSurfaceNames.RadialMenu )]
    [InlineData( CommandNames.FindText, Find )]
    public void ASurfaceThatServesDrawingKeepsPassthroughAndItsInput( string command, string surface )
    {
        var s = Scenario.Start( );
        s.App.PassthroughSupported = true;
        s
            .Command( CommandNames.PassthroughDrawToggle )
            .Command( command );

        Assert.Contains( surface, s.Surfaces );
        Assert.True( s.App.Passthrough );

        // With drawing stopped, only the open surface still takes input.
        s.Command( CommandNames.PassthroughDrawToggle );

        Assert.Contains( surface, s.Surfaces );
        Assert.True( s.App.Passthrough );
        Assert.False( s.App.PassingThrough );
    }

    private static Scenario OnTheFirstOfTwoPages( ) => Scenario
        .Start( )
        .Command( CommandNames.NewScene )
        .Command( CommandNames.PreviousScene );

    private static void ChangePage( Scenario s )
    {
        var before = s.Scene.Id;
        s.Command( CommandNames.NextScene );
        Assert.NotEqual( before, s.Scene.Id );
    }

    private static string[] Sorted( Scenario s ) => [.. s.Surfaces.Order( StringComparer.Ordinal )];
}
