using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PanelKeyRoutingTests
{
    [Theory]
    [InlineData( CommandNames.ToggleSceneList, TestKeys.F3, TestSurfaceNames.Boards )]
    [InlineData( CommandNames.ToggleHelp, TestKeys.F1, TestSurfaceNames.Help )]
    [InlineData( CommandNames.OpenCommandPalette, TestKeys.CtrlK, TestSurfaceNames.Palette )]
    public void RealPanelCanCloseWithItsOpeningShortcut( string command, string chord, string surface )
    {
        var s = Scenario
            .Start( )
            .Command( command );

        Assert.Contains( surface, s.Surfaces );
        s.Key( chord );
        Assert.DoesNotContain( surface, s.Surfaces );
    }

    [Theory]
    [InlineData( TestKeys.F11, "configurator" )]
    [InlineData( TestKeys.CtrlK, "palette" )]
    public void HelpPassesAllowedCommandsToRealSurfaces( string key, string expected )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleHelp )
            .Key( key );

        if ( expected == "palette" )
        {
            Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
            s.Key( TestKeys.Escape );
            Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
        }
        else
        {
            Assert.Contains( s.Effects, effect => effect is LaunchConfigurator );
        }

        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
    }

    [Fact]
    public void PickerAndExportProgressOwnEscapeBeforeTextAndCanvas( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "draft" );

        var picker = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:picker" ).Bounds.Center;

        s
            .Press( picker.X, picker.Y )
            .Release( );

        Assert.Contains( TestSurfaceNames.Picker, s.Surfaces );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( TestSurfaceNames.Picker, s.Surfaces );
        Assert.Contains( TestSurfaceNames.Text, s.Surfaces );
        s
            .Key( TestKeys.Enter )
            .Command( CommandNames.SaveCanvasPng );

        Assert.Contains( "export", s.Surfaces );
        s.Key( TestKeys.Escape );
        Assert.Single( s.Effects.OfType<CancelOperation>( ) );
        Assert.Single( s.Scene.Shapes );
    }

    [Theory]
    [InlineData( TestSurfaceNames.Palette, TestKeys.Delete )]
    [InlineData( TestSurfaceNames.Palette, TestKeys.Left )]
    [InlineData( TestSurfaceNames.Palette, TestKeys.CtrlZ )]
    [InlineData( TestSurfaceNames.Palette, TestKeys.CtrlQ )]
    [InlineData( TestSurfaceNames.Menu, TestKeys.Delete )]
    [InlineData( TestSurfaceNames.Menu, "E" )]
    [InlineData( TestSurfaceNames.Menu, TestKeys.CtrlZ )]
    [InlineData( TestSurfaceNames.Menu, TestKeys.CtrlQ )]
    public void ModalPanelNeverLeaksEditingOrExitKeys( string panel, string key )
    {
        var s = PanelScenario.Selected( );
        PanelScenario.Open( s, panel );
        var before = s.Session;
        var effects = s.Effects.Count;
        s.Key( key );
        Assert.Same( before, s.Session );
        Assert.Equal( effects, s.Effects.Count );
        Assert.Contains( panel, s.Surfaces );
    }

    [Theory]
    [InlineData( TestSurfaceNames.Palette )]
    [InlineData( TestSurfaceNames.Menu )]
    [InlineData( TestSurfaceNames.Help )]
    [InlineData( TestSurfaceNames.Boards )]
    [InlineData( TestSurfaceNames.Toolbar )]
    [InlineData( TestSurfaceNames.Properties )]
    public void HeldNavigationContinuesWithinAPanelButStopsAfterPointerFocusChanges( string panel )
    {
        var s = PanelScenario.Selected( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.SelectAllObjects );

        PanelScenario.Open( s, panel );
        if ( panel == "boards" )
        {
            // The panel opens on the page shown; its boards are a list to hold Down in.
            s.Key( TestKeys.Tab );
        }

        s.Key( TestKeys.Down );
        var first = Focus( s, panel );
        s.Key( TestKeys.Down, repeat: true );
        var second = Focus( s, panel );
        Assert.NotEqual( first.Key, second.Key );
        var surface = s.App.State.Surfaces.Items.Single( item => item.Id.Value == panel );

        // Panel reflow can move rows when toolbar chrome changes; click the current row's bounds.
        var target = s
            .App.Build( )
            .Single( node => node.Key == first.Key );

        s.Press( target.Bounds.Center.X, target.Bounds.Center.Y );

        string CurrentFocus( ) => surface is WidgetSurface widgets
            ? widgets.Focus!
            : Focus( s, panel )
                .Key.ToString( );

        var afterPointer = CurrentFocus( );
        if ( surface is not WidgetSurface )
        {
            Assert.Equal( first.Key.ToString( ), afterPointer );
        }

        s.Key( TestKeys.Down, repeat: true );
        Assert.Equal( afterPointer, CurrentFocus( ) );
        s.Release( );
    }

    private static DisplayNode Focus( Scenario s, string panel ) => s
        .App.Build( )
        .Single( node => node.Key.Owner.StartsWith( panel + ":", StringComparison.Ordinal ) &&
                         node.Payload is WidgetVisual { Focused: true } visual &&
                         (panel != "palette" || visual.Kind == WidgetKind.Command) );
}
