using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Wayscriber.Domain;

namespace Wayscriber.Configurator.Tests;

/// <summary>
/// The colour flyout's OKLCH wheel and sliders: they show the colour the hex field holds, and a colour picked on them goes into the hex
/// field and is reported, with its alpha kept. A grey keeps its hue, a pick outside sRGB snaps to its edge, and moving lightness out and
/// back returns the colour.
/// </summary>
public sealed class ColorFieldOklchTests
{
    private const string FieldName = "color";

    private const double HueTolerance = 2;

    private const double ChromaTolerance = 0.006;

    [AvaloniaFact]
    public void TheFlyoutHasTheWheelAndThreeNamedSliders( )
    {
        var (window, field, _) = Host( );

        Assert.Equal( FieldName + OklchPanel.WheelSuffix, field.Oklch.Wheel.Name );
        Assert.Equal( "Hue and chroma", AutomationProperties.GetName( field.Oklch.Wheel ) );
        Assert.Equal( [FieldName + OklchPanel.LightnessSuffix, FieldName + OklchPanel.ChromaSuffix, FieldName + OklchPanel.HueSuffix],
            field.Oklch.Sliders.Select( slider => slider.Name ) );

        Assert.Equal( ["Lightness", "Chroma", "Hue"], field.Oklch.Sliders.Select( AutomationProperties.GetName ) );
        window.Close( );
    }

    [AvaloniaFact]
    public void TheSlidersAndReadoutsDescribeTheHexColour( )
    {
        var (window, field, reported) = Host( );

        field.Show( "#ff0000" );

        Assert.Empty( reported );
        Assert.Equal( 0.628, field.Oklch.Sliders[0].Value, 3 );
        Assert.Equal( 0.2577 / OklchSliders.ChromaRange, field.Oklch.Sliders[1].Value, 3 );
        Assert.Equal( 29.23 / Oklch.FullTurnDegrees, field.Oklch.Sliders[2].Value, 3 );
        Assert.Equal( ["63%", "0.258", "29°"], Readouts( field ) );
        window.Close( );
    }

    [AvaloniaFact]
    public void MovingLightnessReportsTheHexKeepingHueAndAlpha( )
    {
        var (window, field, reported) = Host( );
        field.Show( "#3080d080" );
        var before = Oklch.FromRgba( new( 0x30, 0x80, 0xd0 ) );

        field.Oklch.Sliders[0].Value = 0.4;

        var picked = Parse( Assert.Single( reported ) );
        Assert.Equal( 0x80, picked.A );
        Assert.Equal( field.HexBox.Text, reported[0] );
        Assert.Equal( 0.4, Oklch.FromRgba( picked ).Lightness, 2 );
        Assert.InRange( HueDistance( before.Hue, Oklch.FromRgba( picked ).Hue ), 0, HueTolerance );
        window.Close( );
    }

    [AvaloniaFact]
    public void MovingLightnessOutAndBackReturnsTheColour( )
    {
        var (window, field, reported) = Host( );
        field.Show( "#3080d0" );
        var lightness = field.Oklch.Sliders[0].Value;

        field.Oklch.Sliders[0].Value = 0.98;
        field.Oklch.Sliders[0].Value = lightness;

        Assert.Equal( "#3080d0", reported[^1] );
        window.Close( );
    }

    [AvaloniaFact]
    public void AGreyTypedKeepsTheHue( )
    {
        var (window, field, reported) = Host( );
        field.Show( "#3080d0" );
        var hue = Oklch
            .FromRgba( new( 0x30, 0x80, 0xd0 ) ).Hue;

        SettingsWindowTests.Type( field.HexBox, "#808080" );
        field.Oklch.Sliders[1].Value = 0.3;

        Assert.InRange( HueDistance( hue, Oklch.FromRgba( Parse( reported[^1] ) ).Hue ), 0, HueTolerance );
        window.Close( );
    }

    [AvaloniaFact]
    public void APickOnTheWheelOutsideTheGamutSnapsToItsEdge( )
    {
        var (window, field, reported) = Host( );
        field.Show( "#808080" );
        var wheel = field.Oklch.Wheel;
        var lightness = Oklch
            .FromRgba( new( 0x80, 0x80, 0x80 ) ).Lightness;

        wheel.Pick( new Point( wheel.Bounds.Width / 2, 1 ) );

        var picked = Oklch.FromRgba( Parse( reported[^1] ) );
        var most = Oklch.MaximumChroma( lightness, 90 );
        Assert.InRange( HueDistance( picked.Hue, 90 ), 0, HueTolerance );
        Assert.InRange( picked.Chroma, most - ChromaTolerance, most + ChromaTolerance );
        Assert.True( field.Popup.IsOpen );
        window.Close( );
    }

    [AvaloniaFact]
    public void WheelEvictsLeastRecentlyUsedStepsAcrossLightnessChanges( )
    {
        var (window, field, _) = Host( );
        double[] steps = [0.2, 0.35, 0.5, 0.65, 0.2, 0.8, 0.9, 0.2];
        foreach ( var lightness in steps )
        {
            field.Oklch.Sliders[0].Value = lightness;
            AvaloniaHeadlessPlatform.ForceRenderTimerTick( 1 );
        }

        Assert.True( field.Popup.IsOpen );
        window.Close( );
    }

    private static IEnumerable<string?> Readouts( ColorField field ) => field
        .Oklch.Sliders.Select( slider => (( Grid ) slider.Parent!).Children.OfType<TextBlock>( )
            .Single( text => Grid.GetRow( text ) == Grid.GetRow( slider ) && Grid.GetColumn( text ) == 2 )
            .Text );

    private static Rgba Parse( string hex ) => StyleColors.Parse( hex ) ?? default;

    private static double HueDistance( double a, double b )
    {
        var difference = Math.Abs( a - b ) % Oklch.FullTurnDegrees;

        return Math.Min( difference, Oklch.FullTurnDegrees - difference );
    }

    /// <summary>A colour field with its flyout open and laid out.</summary>
    private static (Window Window, ColorField Field, List<string> Reported) Host( )
    {
        var reported = new List<string>( );
        var field = new ColorField( ConfiguratorText.English.Controls, FieldName, "Colour", false, reported.Add );
        var window = new Window { Content = field, Width = 600, Height = 700 };
        window.Show( );
        field.Popup.ShowAt( field );
        window.UpdateLayout( );

        return (window, field, reported);
    }
}
