using System.Reflection;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

/// <summary>
/// Every colour setting reads hex colours through one grammar, so a text works for all of them or for none: <c>#fff</c> once worked as a
/// drag colour while laser, status bar, Help, click highlight and board colours reset it.
/// </summary>
public sealed class ColorSettingTests
{
    /// <summary>"#rrggbbaa", the form with alpha, which only the accent refuses.</summary>
    private const int AlphaFormLength = 9;

    /// <summary>What one setting keeps of a text, and what it keeps of a text it refuses.</summary>
    private sealed record Setting( Func<string, string?> Kept, string? Refused, bool Opaque = false );

    private static readonly Dictionary<string, Setting> Settings = new( StringComparer.Ordinal )
    {
        ["DragButtonConfig.DragColor"] = new( value => new DragButtonConfig { DragColor = value }.Normalize( ).DragColor, null ),
        ["DragButtonConfig.ShiftDragColor"] = new( value => new DragButtonConfig { ShiftDragColor = value }.Normalize( ).ShiftDragColor, null ),
        ["DragButtonConfig.CtrlDragColor"] = new( value => new DragButtonConfig { CtrlDragColor = value }.Normalize( ).CtrlDragColor, null ),
        ["DragButtonConfig.CtrlShiftDragColor"] =
            new( value => new DragButtonConfig { CtrlShiftDragColor = value }.Normalize( ).CtrlShiftDragColor, null ),
        ["DragButtonConfig.TabDragColor"] = new( value => new DragButtonConfig { TabDragColor = value }.Normalize( ).TabDragColor, null ),
        ["ClickHighlightConfig.FillColor"] = new( value => new ClickHighlightConfig { FillColor = value }.Normalize( ).FillColor, "#00000000" ),
        ["ClickHighlightConfig.OutlineColor"] = new( value => new ClickHighlightConfig { OutlineColor = value }.Normalize( ).OutlineColor, "#ffc107ff" ),
        ["PresentationConfig.LaserColor"] = new( value => new PresentationConfig { LaserColor = value }.Normalize( ).LaserColor, "#ff291f" ),
        ["PresentationConfig.StatusBarBackground"] =
            new( value => new PresentationConfig { StatusBarBackground = value }.Normalize( ).StatusBarBackground, null ),
        ["PresentationConfig.StatusBarText"] = new( value => new PresentationConfig { StatusBarText = value }.Normalize( ).StatusBarText, null ),
        ["PresentationConfig.ZoomPillBackground"] =
            new( value => new PresentationConfig { ZoomPillBackground = value }.Normalize( ).ZoomPillBackground, null ),
        ["PresentationConfig.ZoomPillText"] = new( value => new PresentationConfig { ZoomPillText = value }.Normalize( ).ZoomPillText, null ),
        ["PresentationConfig.HelpBackground"] = new( value => new PresentationConfig { HelpBackground = value }.Normalize( ).HelpBackground, null ),
        ["PresentationConfig.HelpBorderColor"] = new( value => new PresentationConfig { HelpBorderColor = value }.Normalize( ).HelpBorderColor, null ),
        ["PresentationConfig.HelpTextColor"] = new( value => new PresentationConfig { HelpTextColor = value }.Normalize( ).HelpTextColor, null ),
        ["BoardTemplateConfig.Color"] = new( value => Usable( Template( ) with { Color = value } )?.Color, null ),
        ["BoardTemplateConfig.PenColor"] = new( value => Usable( Template( ) with { Color = "#ffffff", PenColor = value } )?.PenColor, null ),
        ["UiConfig.Accent"] = new( value => new UiConfig { Accent = value }.Normalize( ).Accent, UiAccentNames.Default, Opaque: true )
    };

    /// <summary>The default pen colour, which takes a drawing colour name and never hex.</summary>
    private static readonly string[] NotHex = ["DrawingConfig.DefaultColor"];

    public static TheoryData<string, string> Accepted => Cases( "#ABC", "#a1b2c3", "#A1B2C3D4", " #abc " );

    public static TheoryData<string, string> Refused => Cases( "abc", "a1b2c3", "#abcd", "#12345", "#1234567", "#gg0000", "# abcde", "#a1b2c3d4e5" );

    [Theory]
    [MemberData( nameof( Accepted ) )]
    public void EveryColourSettingKeepsTheSameHexColours( string setting, string text )
    {
        var rule = Settings[setting];
        var kept = rule.Kept( text );

        if ( rule.Opaque && text.Trim( ).Length == AlphaFormLength )
        {
            Assert.Equal( rule.Refused, kept );

            return;
        }

        Assert.Equal( text.Trim( ), kept, ignoreCase: true );
    }

    [Theory]
    [MemberData( nameof( Refused ) )]
    public void EveryColourSettingRefusesTheSameTexts( string setting, string text )
    {
        var rule = Settings[setting];

        Assert.Equal( rule.Refused, rule.Kept( text ) );
    }

    /// <summary>A colour setting added later joins the table above, so it cannot take a grammar of its own.</summary>
    [Fact]
    public void TheTableCoversEveryColourSetting( ) => Assert.Equal( ColourProperties( ), TabledColourProperties( ) );

    /// <summary>Every string setting of a configuration record named as a colour or a background, as Type.Property.</summary>
    private static IEnumerable<string> ColourProperties( ) => typeof( AppConfig )
        .Assembly.GetTypes( )
        .Where( type => type.Name.EndsWith( "Config", StringComparison.Ordinal ) )
        .SelectMany( type => type
            .GetProperties( BindingFlags.Instance | BindingFlags.Public )
            .Where( property => property.PropertyType == typeof( string ) && IsColourName( property.Name ) )
            .Select( property => type.Name + "." + property.Name ) )
        .Except( NotHex )
        .Order( StringComparer.Ordinal );

    private static IEnumerable<string> TabledColourProperties( ) => Settings.Keys
        .Where( key => IsColourName( key[(key.IndexOf( '.' ) + 1)..] ) )
        .Order( StringComparer.Ordinal );

    private static bool IsColourName( string name ) =>
        name.Contains( "Color", StringComparison.Ordinal ) || name.EndsWith( "Background", StringComparison.Ordinal );

    private static TheoryData<string, string> Cases( params string[] texts )
    {
        var cases = new TheoryData<string, string>( );
        foreach ( var setting in Settings.Keys )
        {
            foreach ( var text in texts )
            {
                cases.Add( setting, text );
            }
        }

        return cases;
    }

    private static BoardTemplateConfig Template( ) => new( ) { Id = "probe", Name = "Probe", Paper = "plain" };

    private static BoardTemplateConfig? Usable( BoardTemplateConfig template ) => template.IsValid ? template.Normalize( ) : null;
}
