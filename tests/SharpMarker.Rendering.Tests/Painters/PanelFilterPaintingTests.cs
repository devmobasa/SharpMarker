using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// Help and the boards panel show what typing filters them by as every other text field does: with a caret, and with a line under a
/// composition.
/// </summary>
public sealed class PanelFilterPaintingTests
{
    private const int Width = 1280;

    private const int Height = 900;

    private const int Scale = 2;

    /// <summary>The part of the header that holds the filter; its title stands before it.</summary>
    private const float FilterShare = 0.5f;

    [Theory]
    [InlineData( CommandNames.ToggleHelp, "help:title" )]
    [InlineData( CommandNames.ToggleSceneList, "boards:header" )]
    public void TheCaretStandsWhereTheInputMethodPutsIt( string command, string header )
    {
        using var atTheStart = Paint( Open( command ).Send( new TextPreedit( 0, "page", 0, 0 ) ), header );
        using var atTheEnd = Paint( Open( command ).Send( new TextPreedit( 0, "page", 0, 4 ) ), header );

        Assert.False( atTheEnd.GetPixelSpan( ).SequenceEqual( atTheStart.GetPixelSpan( ) ) );
    }

    [Theory]
    [InlineData( CommandNames.ToggleHelp, "help:title" )]
    [InlineData( CommandNames.ToggleSceneList, "boards:header" )]
    public void ACompositionIsUnderlinedUntilItIsCommitted( string command, string header )
    {
        using var composing = Paint( Open( command ).Send( new TextPreedit( 0, "page", 0, 4 ) ), header );
        using var committed = Paint( Open( command ).Text( "page" ), header );

        Assert.True( LongestLine( composing ) > LongestLine( committed ) * 2, "The composition has no line under it." );
    }

    private static Scenario Open( string command ) => Scenario
        .Start( new AppConfig { Ui = new( ) { ReducedMotion = ReducedMotion.On } }, Session.Create( ), new( Width, Height ) )
        .Command( command );

    private static SKBitmap Paint( Scenario s, string header )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var node = Assert.Single( s.App.Build( ), item => item.Key.Owner == header );
        using var frame = new SKBitmap( Width * Scale, Height * Scale, SKColorType.Rgba8888, SKAlphaType.Premul );

        composer.Render( frame, [node], new( new( Width, Height ) ), Scale );

        var bounds = node.Bounds;
        var left = bounds.Right - bounds.Width * FilterShare;
        var area = new SKRect( left * Scale, bounds.Top * Scale, bounds.Right * Scale, bounds.Bottom * Scale );
        using var part = new SKBitmap( );
        Assert.True( frame.ExtractSubset( part, SKRectI.Floor( area ) ) );

        return part.Copy( );
    }

    /// <summary>The longest run of drawn pixels in one row, which a line has and letters do not.</summary>
    private static int LongestLine( SKBitmap bitmap )
    {
        var longest = 0;
        for ( var y = 0; y < bitmap.Height; y++ )
        {
            var run = 0;
            for ( var x = 0; x < bitmap.Width; x++ )
            {
                run = bitmap.GetPixel( x, y ).Alpha > 0 ? run + 1 : 0;
                longest = Math.Max( longest, run );
            }
        }

        return longest;
    }
}
