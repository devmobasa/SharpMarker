using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class InlinePenFeelTests
{
    [Theory]
    [InlineData( ToolbarStrokeControls.Meter )]
    [InlineData( ToolbarStrokeControls.Stepper )]
    public void InlineControlsSetBothLevelsWithPointerWheelAndKeysAndSaveTheirSettings( ToolbarStrokeControls mode )
    {
        var s = Start( mode );
        var smoothing = Control( s, "pen-feel-smoothing" );
        var detection = Control( s, "pen-feel-detection" );
        Assert.Equal( 132, smoothing.Bounds.Width );
        Assert.Equal( 132, detection.Bounds.Width );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "toolbar:pen-feel" );
        var point = LevelControlLayout.Bar( smoothing.Bounds, 4, 6 ).Center;
        if ( mode == ToolbarStrokeControls.Stepper )
        {
            point = LevelControlLayout.Increase( smoothing.Bounds ).Center;
        }

        s.Press( point.X, point.Y ).Release( );
        Assert.Equal( 4, s.Session.Tools.SmoothingPasses );
        Assert.Contains( s.Effects, effect => effect is SaveConfiguration { Config.Drawing.SmoothingPasses: 4 } );
        s.Move( detection.Bounds.Center.X, detection.Bounds.Center.Y ).Scroll( -1 );
        Assert.Equal( 2, s.App.State.Config.Drawing.RecognitionSensitivity );
        Assert.Contains( s.Effects, effect => effect is SaveConfiguration { Config.Drawing.RecognitionSensitivity: 2 } );
        Assert.DoesNotContain( "pen-feel", s.Surfaces );

        s.Command( CommandNames.FocusToolbar );
        for ( var step = 0; step < 100 && Control( s, "pen-feel-smoothing" ).Payload is not WidgetVisual { Focused: true }; step++ )
        {
            s.Key( "Tab" );
        }

        Assert.IsType<WidgetVisual>( Control( s, "pen-feel-smoothing" ).Payload );
        s.Key( "ArrowRight" );
        Assert.Equal( 5, s.Session.Tools.SmoothingPasses );
        s.Key( "Tab" ).Key( "ArrowLeft" );
        Assert.Equal( 1, s.App.State.Config.Drawing.RecognitionSensitivity );
        s.Key( "Shift+Tab" ).Key( "ArrowLeft" );
        Assert.Equal( 4, s.Session.Tools.SmoothingPasses );
    }

    [Theory]
    [InlineData( ToolbarStrokeControls.Meter )]
    [InlineData( ToolbarStrokeControls.Stepper )]
    public void ReloadReplacesTheOpenPanelWithInlineControlsAndReturningRestoresTheChip( ToolbarStrokeControls mode )
    {
        var s = Start( ToolbarStrokeControls.Panel );
        var chip = s.App.Build( ).Single( node => node.Key.Owner == "toolbar:pen-feel" ).Bounds.Center;
        s.Press( chip.X, chip.Y ).Release( );
        Assert.Contains( "pen-feel", s.Surfaces );
        var config = s.App.State.Config;

        s.App.ApplyConfiguration( config with { Toolbar = config.Toolbar with { StrokeControls = mode } } );
        Assert.DoesNotContain( "pen-feel", s.Surfaces );
        Assert.NotNull( Control( s, "pen-feel-smoothing" ) );
        s.App.ApplyConfiguration( config );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "toolbar:pen-feel" );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "toolbar:" + "pen-feel-smoothing" );
    }

    private static Scenario Start( ToolbarStrokeControls mode ) => Scenario
        .Start( new AppConfig { Toolbar = new( ) { StrokeControls = mode, Scale = 1 } }, size: new( 1920, 1080 ) )
        .Command( CommandNames.ToggleShapePen );

    private static DisplayNode Control( Scenario s, string property ) => s.App.Build( ).Single( node => node.Key.Owner == "toolbar:" + property );
}
