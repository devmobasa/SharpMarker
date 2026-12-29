using System.Collections.Immutable;
using System.Diagnostics;
using SkiaSharp;
using Wayscriber.Config;
using Wayscriber.Domain;

namespace Wayscriber.Rendering.Tests;

[Collection( "Rendering frame budgets" )]
public sealed class RenderProfileBudgetTests
{
    private const int HoverWidth = 3840;

    private const int HoverHeight = 2160;

    private const int HoverFrames = 21;

    /// <summary>
    /// How much longer a hover frame on a 4K output may take in a profile than without one. Copying the whole output (33 MB) or testing every
    /// pixel between two far corners against the damage takes several times this; remapping two small swatches takes microseconds.
    /// </summary>
    private const double ProfileHoverMilliseconds = 4;

    /// <summary>
    /// Hovering two swatches in far corners of a 4K output damages only them. A profile copies and remaps only those pixels, row span by row
    /// span, not the whole output nor every pixel of the box around both, so the frame costs about what it does without a profile.
    /// </summary>
    [Theory]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [Trait( "Category", "Performance" )]
    public void AHoverFrameRemapsOnlyWhatItDamages( bool canvas, bool ui )
    {
        var plain = HoverMilliseconds( InkColors.AsDrawn );
        var mapped = HoverMilliseconds( InkColors.Custom( RenderProfilePaintingTests.Mapping( ), StrokeHalo.Off, canvas, ui ) );

        Assert.True( mapped - plain < ProfileHoverMilliseconds, $"A hover frame took {mapped:F2} ms in the profile, {plain:F2} ms without." );
    }

    /// <summary>The median time of frames that hover and leave two swatches in opposite corners of the output, in this profile.</summary>
    private static double HoverMilliseconds( InkColors colors )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, colors: ( ) => colors );
        using var target = new SKBitmap( HoverWidth, HoverHeight, SKColorType.Rgba8888, SKAlphaType.Premul );
        var viewport = new Viewport( new( HoverWidth, HoverHeight ) );
        var frames = new[] { HoverFrame( false ), HoverFrame( true ) };
        composer.Render( target, frames[0], viewport );
        composer.Render( target, frames[1], viewport );

        var times = new double[HoverFrames];
        for ( var index = 0; index < HoverFrames; index++ )
        {
            var started = Stopwatch.GetTimestamp( );
            composer.Render( target, frames[index % 2], viewport );
            times[index] = Stopwatch.GetElapsedTime( started ).TotalMilliseconds;
        }

        Array.Sort( times );

        return times[HoverFrames / 2];
    }

    private static ImmutableArray<DisplayNode> HoverFrame( bool hovered )
    {
        var near = Swatch( "near", new( 20, 20, 60, 60 ), hovered );
        var far = Swatch( "far", new( HoverWidth - 60, HoverHeight - 60, HoverWidth - 20, HoverHeight - 20 ), hovered );
        var board = ComposerTests.Frame( [ComposerTests.Box( 100, 100, RenderProfilePaintingTests.Red )], board: new( 255, 255, 255 ) );

        return board
            .Add( near )
            .Add( far );
    }

    private static DisplayNode Swatch( string owner, Rect2 bounds, bool hovered ) =>
        new( new( NodeLayer.Chrome, owner, 0 ), bounds, NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Swatch, "red" ) { Color = RenderProfilePaintingTests.Red, Hovered = hovered } );
}
