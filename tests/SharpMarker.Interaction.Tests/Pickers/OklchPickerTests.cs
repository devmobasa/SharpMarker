using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The colour picker's OKLCH wheel and sliders: a press picks hue and chroma at the current lightness, a pick outside sRGB snaps to its
/// edge, the sliders change one channel each, and a typed hex is kept exactly.
/// </summary>
public sealed class OklchPickerTests
{
    /// <summary>How far a hue may move when its colour is rounded to 8 bits.</summary>
    private const double HueTolerance = 2;

    /// <summary>How far chroma or lightness may move when a colour is rounded to 8 bits.</summary>
    private const double ChromaTolerance = 0.006;

    [Fact]
    public void APressOnTheWheelPicksHueAndChromaAtTheCurrentLightness( )
    {
        var s = Picker( "#808080" );
        var regions = Regions( s );
        var lightness = Oklch
            .FromRgba( Pen( s ) ).Lightness;

        var wheel = regions.Wheel;
        s
            .Press( wheel.Center.X + regions.WheelRadius * 0.2f, wheel.Center.Y )
            .Release( );

        var picked = Oklch.FromRgba( Pen( s ) );
        Assert.Equal( lightness, picked.Lightness, 2 );
        Assert.InRange( HueDistance( picked.Hue, 0 ), 0, HueTolerance );
        Assert.InRange( picked.Chroma, 0.2 * ChromaWheel.RimChroma - ChromaTolerance, 0.2 * ChromaWheel.RimChroma + ChromaTolerance );
    }

    [Fact]
    public void APickOutsideTheGamutSnapsToTheMostChromaShownThere( )
    {
        var s = Picker( "#808080" );
        var regions = Regions( s );
        var lightness = Oklch
            .FromRgba( Pen( s ) ).Lightness;

        s
            .Press( regions.Wheel.Center.X, regions.Wheel.Top + 1 )
            .Release( );

        var picked = Oklch.FromRgba( Pen( s ) );
        var most = Oklch.MaximumChroma( lightness, 90 );
        Assert.InRange( HueDistance( picked.Hue, 90 ), 0, HueTolerance );
        Assert.InRange( picked.Chroma, most - ChromaTolerance, most + ChromaTolerance );
        Assert.True( picked.Chroma < ChromaWheel.RimChroma * 0.9 );
    }

    [Fact]
    public void LightnessMovesAloneAndMovingItBackReturnsTheColour( )
    {
        var s = Picker( "#3080D0" );
        var regions = Regions( s );
        var before = Oklch.FromRgba( Pen( s ) );
        var track = regions.Track( PickerSlider.Lightness );

        s
            .Press( track.Left + track.Width * 0.97f, track.Center.Y )
            .Move( track.Left + track.Width * ( float ) before.Lightness, track.Center.Y )
            .Release( );

        var after = Oklch.FromRgba( Pen( s ) );
        Assert.InRange( HueDistance( before.Hue, after.Hue ), 0, HueTolerance );
        Assert.InRange( after.Chroma, before.Chroma - ChromaTolerance, before.Chroma + ChromaTolerance );
        Assert.InRange( after.Lightness, before.Lightness - ChromaTolerance, before.Lightness + ChromaTolerance );
    }

    [Fact]
    public void TheChromaSliderStopsAtTheGamutAndTheHueSliderTurnsTheHue( )
    {
        var s = Picker( "#3080D0" );
        var regions = Regions( s );
        var chroma = regions.Track( PickerSlider.Chroma );
        var hue = regions.Track( PickerSlider.Hue );
        var before = Oklch.FromRgba( Pen( s ) );

        s
            .Press( chroma.Right, chroma.Center.Y )
            .Release( );

        var vivid = Oklch.FromRgba( Pen( s ) );
        var most = Oklch.MaximumChroma( before.Lightness, before.Hue );
        Assert.InRange( vivid.Chroma, most - ChromaTolerance, most + ChromaTolerance );

        s
            .Press( hue.Left + hue.Width / 2, hue.Center.Y )
            .Release( );

        Assert.InRange( HueDistance( Oklch.FromRgba( Pen( s ) ).Hue, 180 ), 0, HueTolerance );
    }

    [Fact]
    public void TheOpacitySliderSetsAlphaAlone( )
    {
        var s = Picker( "#3080D0" );
        var alpha = Regions( s )
            .Track( PickerSlider.Alpha );

        s
            .Press( alpha.Left + alpha.Width / 2, alpha.Center.Y )
            .Release( );

        Assert.Equal( new Rgba( 0x30, 0x80, 0xD0, 128 ), Pen( s ) );
    }

    [Fact]
    public void ATypedHexIsKeptExactlyAndTheReadoutsDescribeIt( )
    {
        var s = Picker( "#FF0000" );

        var visual = Assert.IsType<ColorPickerVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == "picker" )
            .Payload );

        Assert.Equal( new Rgba( 255, 0, 0 ), Pen( s ) );
        Assert.Equal( new PickerReadouts( "63%", "0.258", "29°", "100%" ), visual.Readouts );
        Assert.Equal( new PickerLabels( "Pen colour", "Original", "Preview", "Lightness", "Chroma", "Hue", "Opacity" ), visual.Labels );
    }

    [Fact]
    public void DraggingTheWheelKeepsTheStaticNodesAndTheHexFollows( )
    {
        var s = Picker( "#808080" );
        var regions = Regions( s );
        var copy = s
            .App.Build( )
            .Single( node => node.Key.Owner == "picker:copy" );

        s
            .Press( regions.Wheel.Center.X, regions.Wheel.Center.Y )
            .Move( regions.Wheel.Center.X - 20, regions.Wheel.Center.Y + 10 );

        var frame = s.App.Build( );
        Assert.Same( copy, frame.Single( node => node.Key.Owner == "picker:copy" ) );
        Assert.Equal( Pen( s )
            .ToHex( ), Assert.IsType<WidgetVisual>( frame
                .Single( node => node.Key.Owner == "picker:hex" )
                .Payload )
            .Label );
    }

    internal static double HueDistance( double a, double b )
    {
        var difference = Math.Abs( a - b ) % Oklch.FullTurnDegrees;

        return Math.Min( difference, Oklch.FullTurnDegrees - difference );
    }

    /// <summary>The pen's colour picker, opened from the toolbar and set to <paramref name="hex"/>.</summary>
    internal static Scenario Picker( string hex, Scenario? scenario = null )
    {
        var s = scenario ?? Scenario.Start( size: new( 1280, 900 ) );
        var chip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:picker" ).Bounds;

        s
            .Press( chip.Center.X, chip.Center.Y )
            .Release( )
            .Key( TestKeys.CtrlA )
            .Text( hex );

        return s;
    }

    internal static PickerRegions Regions( Scenario s ) => new( s
        .App.Build( )
        .Single( node => node.Key.Owner == "picker" )
        .Bounds );

    internal static Rgba Pen( Scenario s ) => (s.App.State.PreviewTools ?? s.App.State.Session.Tools).StyleFor( Tool.Pen ).Stroke;
}
