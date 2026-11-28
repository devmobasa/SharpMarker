using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class PanelWheelTests
{
    [Theory]
    [InlineData( CommandNames.OpenCommandPalette, TestNodeNames.Palette )]
    [InlineData( CommandNames.OpenSelectionProperties, TestNodeNames.Menu )]
    [InlineData( CommandNames.ToggleHelp, TestNodeNames.Help )]
    [InlineData( CommandNames.ToggleSceneList, TestNodeNames.BoardsCard )]
    [InlineData( CommandNames.OpenSessionPanel, "sessions" )]
    public void WheelOverARealListIsHandledAndChangesTheVisibleRows( string command, string owner )
    {
        var s = Scenario.Start( size: new( 400, 400 ) );
        for ( var i = 0; i < 20; i++ )
        {
            s.Command( CommandNames.NewScene );
        }

        s.App.ConfigureSessions( new( "Current", FileOperationsAvailable: true, Recent: Enumerable
            .Range( 0, 20 )
            .Select( i => new RecentSessionItem( $"Recent {i}", $"token{i}" ) )
            .ToImmutableArray( ) ) );

        s.Command( command );
        s.App.SettleVisualTransitions( );
        var rows = owner.Contains( ':', StringComparison.Ordinal ) ? owner : owner + ":row";
        var before = s
            .App.Build( )
            .Where( node => node.Key.Owner == rows )
            .ToArray( );

        Assert.NotEmpty( before );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = new SKBitmap( 400, 400, SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( pixels, s.App.Build( ), s.App.State.Viewport );
        var beforePixels = pixels.Bytes;
        var point = before[0].Bounds.Center;
        // Boards opens on its last page; scroll away from that end rather than further into it.
        var delta = command == CommandNames.ToggleSceneList ? 3 : -3;
        var outcome = s.App.Handle( new Scrolled( 1, point, ScrollAxis.Vertical, delta, ScrollSource.Wheel, Modifiers.None ) );
        Assert.True( outcome.Handled );
        var after = s
            .App.Build( )
            .Where( node => node.Key.Owner == rows )
            .ToArray( );

        Assert.NotEqual( before.Select( node => node.Payload ), after.Select( node => node.Payload ) );
        composer.Render( pixels, s.App.Build( ), s.App.State.Viewport );
        Assert.False( beforePixels.SequenceEqual( pixels.Bytes ), "Consumed wheel input must visibly repaint the list." );
    }
}
