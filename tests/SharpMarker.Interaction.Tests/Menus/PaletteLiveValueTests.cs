using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PaletteLiveValueTests
{
    [Fact]
    public void ShapePenRowNamesTheActionItWillTake( )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.ToggleShapePen );

        s.Command( CommandNames.OpenCommandPalette ).Text( "Shape Pen tool" );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Return to pen", Focused: true, Checked: null } );
    }

    [Fact]
    public void AValueStepShowsTheSameValueAsItsCheckedChoice( )
    {
        var s = Scenario.Start( new AppConfig { Ui = new( ) { Theme = UiTheme.Dark } } );

        s.Command( CommandNames.OpenCommandPalette ).Text( "Interface theme" );
        var value = s.App.Build( ).Select( node => node.Payload ).OfType<WidgetVisual>( )
            .Single( row => row is { Focused: true, Kind: WidgetKinds.Command } ).Detail;
        s.Key( TestKeys.Enter );

        Assert.Equal( "Dark", value );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Kind: WidgetKinds.Command, Label: "Dark", Checked: true } );
    }

    [Fact]
    public void LiveValuesUseTheUpdateAnswerSavedTimeProfileAndToolbarLayoutStep( )
    {
        var s = Scenario.Start( );
        s.App.ConfigurePaletteUpdate( new( s.App.State.Clock.UtcNow.AddHours( -2 ), null ) );
        s.App.ConfigureSessions( new( "Sketch", DateTimeOffset.Now.Date.AddHours( 14 ).AddMinutes( 2 ), FileOperationsAvailable: true ) );
        Assert.Equal( "Up to date · 2 h ago", Detail( s, CommandNames.CheckUpdates ) );
        s.App.ConfigurePaletteUpdate( new( s.App.State.Clock.UtcNow, "2.0" ) );
        Assert.Equal( "Version 2.0 available", Detail( s, CommandNames.CheckUpdates ) );
        Assert.Equal( "Saved 14:02", Detail( s, CommandNames.SaveSession ) );
        s.Command( CommandNames.ColorProfilePrint );
        Assert.Equal( "Print", Detail( s, CommandNames.ColorProfileNormal ) );
        Assert.Equal( "Regular", Detail( s, PaletteCommandNames.Layout ) );
        Assert.Equal( "Toolbar", Detail( s, CommandNames.ToolbarLayoutSimple ) );
    }

    private static string? Detail( Scenario s, string command )
    {
        var label = s.App.Commands.Get( command ).Label;
        s.Command( CommandNames.OpenCommandPalette ).Text( label );
        var visual = s.App.Build( ).Select( node => node.Payload ).OfType<WidgetVisual>( )
            .Single( row => row.Kind == WidgetKinds.Command && row.Label == label );
        s.Key( TestKeys.Escape );

        return visual.Detail;
    }
}
