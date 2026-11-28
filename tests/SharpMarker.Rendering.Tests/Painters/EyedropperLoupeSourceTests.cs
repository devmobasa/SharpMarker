using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// The eyedropper's click reads the screen as it is composed: the canvas, the chrome over it and any colour profile. Its loupe reads the same
/// frame, so it shows what the click would pick, over a panel as over the canvas, and it paints nothing else into the frame, mapped or not.
/// </summary>
public sealed class EyedropperLoupeSourceTests
{
    /// <summary>The colour picker's panel colour, which a click on its margin picks.</summary>
    private static readonly SKColor PickerPanel = new( 24, 25, 28 );

    /// <summary>Over the colour picker on a board the loupe shows the panel the click would pick, not the board under it.</summary>
    [Fact]
    public void OverThePickerTheLoupeShowsThePanelTheClickPicks( )
    {
        var s = Eyedropper( board: true );
        var picker = Picker( s );
        var pointer = new Point2( picker.Left + 4.5f, picker.Center.Y + 0.5f );
        s.Move( pointer.X, pointer.Y );
        var frame = s.App.Build( );
        var loupe = Assert.Single( frame, node => node.Payload is LoupeVisual );
        using var target = Render( frame, s, InkColors.AsDrawn );

        var picked = target.GetPixel( ( int ) pointer.X, ( int ) pointer.Y );
        Assert.Equal( PickerPanel, picked );
        Assert.Equal( picked, Cell( target, loupe, 5, 5 ) );
        Assert.Equal( picked, target.GetPixel( ( int ) loupe.Bounds.Left + 13, ( int ) loupe.Bounds.Bottom - 18 ) );
    }

    /// <summary>
    /// Under a profile that maps only chrome, a loupe over the bare live desktop shows nothing, and the picker panel beneath its place is
    /// mapped as it is without a loupe.
    /// </summary>
    [Fact]
    public void AHiddenLoupeLeavesTheChromeUnderItMappedAsBefore( )
    {
        var mapping = new RenderColorProfile( new( )
        {
            Id = "probe",
            Name = "Probe",
            Mappings = [new( ) { From = "#161920", To = "#FF0000" }]
        } );

        var colors = InkColors.Custom( mapping, StrokeHalo.Off, canvas: false, ui: true );
        var s = Eyedropper( board: false );
        var picker = Picker( s );
        s.Move( picker.Left - 40, picker.Top + 100 );
        var frame = s.App.Build( );
        var loupe = Assert.Single( frame, node => node.Payload is LoupeVisual ).Bounds;

        using var withLoupe = Render( frame, s, colors );
        using var without = Render( [.. frame.Where( node => node.Payload is not LoupeVisual )], s, colors );

        Assert.True( loupe.Right > picker.Left, "The loupe's place does not reach the picker." );
        Assert.Equal( Pixels( without, loupe ), Pixels( withLoupe, loupe ) );
    }

    private static Scenario Eyedropper( bool board )
    {
        var s = Scenario.Start( );
        if ( board )
        {
            s.Command( CommandNames.ToggleWhiteboard );
        }

        s.App.OpenColorPicker( );
        s.App.BeginEyedropper( );

        return s;
    }

    private static Rect2 Picker( Scenario s ) => Assert.Single( s.App.Build( ), node => node.Payload is ColorPickerVisual ).Bounds;

    private static SKBitmap Render( ImmutableArray<DisplayNode> frame, Scenario s, InkColors colors )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, colors: ( ) => colors );
        var target = new SKBitmap( 800, 600, SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( target, frame, s.App.State.Viewport );

        return target;
    }

    /// <summary>The colour in the middle of the loupe's cell in <paramref name="column"/> and <paramref name="row"/>, clear of the rings.</summary>
    private static SKColor Cell( SKBitmap target, DisplayNode node, int column, int row ) => target.GetPixel(
        ( int ) (node.Bounds.Left + LoupeVisual.Padding + (column + 0.5f) * LoupeVisual.Cell),
        ( int ) (node.Bounds.Top + LoupeVisual.Padding + (row + 0.5f) * LoupeVisual.Cell) );

    private static SKColor[] Pixels( SKBitmap target, Rect2 area )
    {
        var pixels = new List<SKColor>( );
        for ( var y = ( int ) area.Top; y < ( int ) area.Bottom; y++ )
        {
            for ( var x = ( int ) area.Left; x < ( int ) area.Right; x++ )
            {
                pixels.Add( target.GetPixel( x, y ) );
            }
        }

        return [.. pixels];
    }
}
