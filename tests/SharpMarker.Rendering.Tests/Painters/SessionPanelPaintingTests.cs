using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>The sessions panel reads like Help and the canvas menu: a panel header, Help's list rows and the shared footer.</summary>
public sealed class SessionPanelPaintingTests
{
    private const int Width = 800;

    private const int Height = 600;

    private const int Scale = 2;

    private const int RecentSessions = 20;

    /// <summary>How near the panel's left edge, in points, no focus ring may come.</summary>
    private const float EdgeReach = 2;

    /// <summary>Where the scroll bar runs along a row's right end, in points from that end.</summary>
    private const float ScrollBarReach = 5;

    /// <summary>How much bluer than red a pixel of the accent's ring is.</summary>
    private const int AccentBlueMargin = 60;

    [Fact]
    public void TheSessionsPanelHasAPanelHeaderAndListRowsWhoseRingStaysInsideThePanel( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var bitmap = new SKBitmap( Width * Scale, Height * Scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        var app = new InteractionController( new AppConfig( ), new ManualTimeProvider( ), text, new( Width, Height ) );
        app.ConfigureSessions( new( "Current", FileOperationsAvailable: true, Recent: Recent( ) ) );
        app.Execute( CommandNames.OpenSessionPanel );
        var nodes = app.Build( );
        var row = nodes.Single( node => node.Key.Owner == "sessions:row" && node.Payload is WidgetVisual { Focused: true } );

        composer.Render( bitmap, nodes, new( new( Width, Height ) ), Scale );

        AssertNoRing( bitmap, row.Bounds, row.Bounds.Left, row.Bounds.Left + EdgeReach );
        AssertNoRing( bitmap, row.Bounds, row.Bounds.Right - ScrollBarReach, row.Bounds.Right );
        Assert.Contains( nodes, node => node.Key.Owner == "sessions:title" && node.Payload is WidgetVisual { Kind: WidgetKind.PanelHeader } );
    }

    private static ImmutableArray<RecentSessionItem> Recent( ) =>
    [
        .. Enumerable
            .Range( 0, RecentSessions )
            .Select( index => new RecentSessionItem( $"Recent {index}", $"token{index}" ) )
    ];

    private static void AssertNoRing( SKBitmap bitmap, Rect2 row, float left, float right )
    {
        for ( var y = ( int ) (row.Top * Scale); y < ( int ) (row.Bottom * Scale); y++ )
        {
            for ( var x = ( int ) (left * Scale); x < ( int ) (right * Scale); x++ )
            {
                var pixel = bitmap.GetPixel( x, y );
                Assert.False( pixel.Blue > pixel.Red + AccentBlueMargin, $"The focus ring reaches the panel's edge at {x}, {y}." );
            }
        }
    }
}
