using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ShapeDragKeyOwnershipTests
{
    [Fact]
    public void ChangingModifiersDuringAHoldStillChoosesTheRequestedCommand( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterRectangleMode )
            .Key( "+" );
        var width = s.Session.Tools.StyleFor( Tool.Rectangle ).Width;

        s.Key( "Ctrl+Shift++", repeat: true );

        Assert.Equal( width, s.Session.Tools.StyleFor( Tool.Rectangle ).Width );
        Assert.Equal( 22.45f, s.Session.Tools.Text.Size, 3 );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ReloadingAnExplicitChordImmediatelyChangesTheNextDragsKeyResolution( bool add )
    {
        var config = new AppConfig( );
        var explicitKeys = config.Keybindings.SetItem( new( CommandIds.PresentToggleInputHud ), ["Ctrl+G"] );
        var s = Scenario
            .StartCanvas( add ? config : config with { Keybindings = explicitKeys } )
            .Command( CommandNames.EnterRectangleMode )
            .Command( CommandNames.SetColorRed );

        s.App.ApplyConfiguration( config with { Keybindings = add ? explicitKeys : config.Keybindings } );
        s
            .Press( 300, 300 )
            .Move( 420, 380 )
            .Key( "Ctrl+G" )
            .Release( );

        Assert.Equal( add, s.App.Widgets.IsChecked( CommandNames.ToggleInputHud ) );
        Assert.Equal( DrawingColors.Named( add ? "red" : "green" ), Assert.Single( s.Scene.Shapes ).Style.Stroke );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AHeldThicknessKeyDoesNotChangeMeaningAcrossADragBoundary( bool startsInside )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterRectangleMode );
        if ( startsInside )
        {
            s
                .Press( 300, 300 )
                .Move( 420, 380 );
        }

        s.Key( "Ctrl+Shift++" );
        var width = s.Session.Tools.StyleFor( Tool.Rectangle ).Width;
        var fontSize = s.Session.Tools.Text.Size;
        if ( startsInside )
        {
            s.Release( );
        }
        else
        {
            s
                .Press( 300, 300 )
                .Move( 420, 380 );
        }

        s.Key( "Ctrl+Shift++", repeat: true );
        Assert.Equal( width, s.Session.Tools.StyleFor( Tool.Rectangle ).Width );
        Assert.Equal( fontSize, s.Session.Tools.Text.Size );
        s
            .Key( "Ctrl+Shift++", pressed: false )
            .Key( "Ctrl+Shift++" );
        if ( !startsInside )
        {
            Assert.True( Preview( s ).Style.Width > width );
        }
    }

    [Theory]
    [InlineData( "Ctrl+G" )]
    [InlineData( "Ctrl+Shift+W" )]
    [InlineData( "Shift+B" )]
    [InlineData( "Ctrl+Shift+K" )]
    public void AnExplicitChordRunsItsCommandBesideThePlainColourBinding( string chord )
    {
        var config = new AppConfig( );
        config = config with { Keybindings = config.Keybindings.SetItem( new( CommandIds.PresentToggleInputHud ), [chord] ) };
        var s = Scenario
            .StartCanvas( config )
            .Command( CommandNames.EnterRectangleMode )
            .Command( CommandNames.SetColorRed );

        s
            .Press( 300, 300 )
            .Move( 420, 380 )
            .Key( chord );

        Assert.True( s.App.Widgets.IsChecked( CommandNames.ToggleInputHud ) );
        Assert.Equal( DrawingColors.Named( "red" ), Preview( s ).Style.Stroke );
        Assert.True( s.App.HasGesture );

        s
            .Key( "G" )
            .Release( );

        Assert.Equal( DrawingColors.Named( "green" ), Assert.Single( s.Scene.Shapes ).Style.Stroke );
    }

    [Fact]
    public void AnExplicitUnavailableChordKeepsItsRefusalInsteadOfChoosingAColour( )
    {
        var config = new AppConfig( );
        config = config with { Keybindings = config.Keybindings.SetItem( new( CommandIds.InputOpenCommandPalette ), ["Ctrl+G"] ) };
        var s = Scenario
            .StartCanvas( config )
            .Command( CommandNames.SetColorRed );

        s
            .Press( 300, 300, Modifiers.Ctrl )
            .Move( 420, 380 )
            .Key( "Ctrl+G" );

        Assert.Equal( DrawingColors.Named( "red" ), Preview( s ).Style.Stroke );
        Assert.Equal( RefusalReason.Busy, s.App.Availability( CommandNames.OpenCommandPalette ).Reason );
        Assert.Equal( UiText.English.Refusals.FinishThePointerInteractionFirst, s.App.State.Notices.Text );
        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        Assert.True( s.App.HasGesture );
    }

    [Fact]
    public void OverridingACommandElsewhereDoesNotProtectItsRemovedDefaultChord( )
    {
        var config = new AppConfig( );
        config = config with { Keybindings = config.Keybindings.SetItem( new( CommandIds.EditRepeatLastObjectAction ), ["F12"] ) };
        var s = Scenario
            .StartCanvas( config )
            .Command( CommandNames.SetColorGreen );

        s
            .Press( 300, 300, Modifiers.Ctrl )
            .Move( 420, 380 )
            .Key( "Ctrl+R" )
            .Release( );

        Assert.Equal( DrawingColors.Named( "red" ), Assert.Single( s.Scene.Shapes ).Style.Stroke );
    }

    [Theory]
    [InlineData( "Ctrl+Shift++", 22.45f )]
    [InlineData( "Ctrl+Shift+-", 17.55f )]
    public void ATextDraftKeepsItsFontSizeChordBesideAMappedDrag( string chord, float expected )
    {
        var config = new AppConfig { Drawing = new( ) { DragTools = new( ) { Right = new( ) { DragTool = DragTool.Line } } } };
        var s = Scenario
            .StartCanvas( config )
            .Command( CommandNames.EnterTextMode );

        s
            .Press( 200, 200 )
            .Release( )
            .Text( "draft" );

        s
            .Press( 300, 300, button: MouseButton.Right )
            .Move( 420, 380 )
            .Key( chord );

        var text = Assert.IsType<TextShape>( s.App.Widgets.TypedShape );
        Assert.Equal( expected, text.TextStyle.Size, 3 );
        Assert.Equal( "draft", text.Text );
        Assert.Equal( 6, Preview( s ).Style.Width );

        s.Release( button: MouseButton.Right );
        Assert.IsType<LineShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( expected, Assert.IsType<TextShape>( s.App.Widgets.TypedShape ).TextStyle.Size, 3 );
    }

    private static Shape Preview( Scenario s )
    {
        var shapes = s.App
            .Build( )
            .Select( node => node.Payload )
            .OfType<Shape>( );

        return Assert.Single( shapes );
    }
}
