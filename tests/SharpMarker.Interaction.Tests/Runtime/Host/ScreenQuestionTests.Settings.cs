using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ScreenQuestionTests
{
    [Theory]
    [InlineData( "toolbar-popup:save" )]
    [InlineData( "toolbar-popup:restore" )]
    public void SessionMenuClicksCannotChangeSavingOrRestoringDuringAQuestion( string option )
    {
        var s = Scenario.Start( new AppConfig { Toolbar = new( ) { Scale = 1 } }, size: new( 1920, 1080 ) );
        var before = s.App.State.Config.Session;
        Open( s, QuestionTarget.Screen );
        ClickQuestionWidget( s, "toolbar:overflow" );
        ClickQuestionWidget( s, "toolbar-popup:session" );

        ClickQuestionWidget( s, option );

        Assert.Equal( before, s.App.State.Config.Session );
        Assert.Equal( s.App.UiText.Capture.QuestionFinishFirst, s.App.State.Notices.Text );
        Assert.DoesNotContain( s.Effects, effect => effect is SaveConfiguration );
    }

    [Theory]
    [InlineData( 0 )]
    [InlineData( 1 )]
    public void PenFeelPopoverClicksCannotChangeDrawingSettingsDuringAQuestion( int section )
    {
        var s = Scenario
            .Start( new AppConfig { Toolbar = new( ) { Scale = 1 } }, size: new( 1920, 1080 ) )
            .Command( CommandNames.ToggleShapePen );

        var drawing = s.App.State.Config.Drawing;
        var smoothing = s.Session.Tools.SmoothingPasses;
        Open( s, QuestionTarget.Screen );
        ClickQuestionWidget( s, "toolbar:pen-feel" );
        var feel = Assert.IsType<PenFeelVisual>( Assert.Single( s.App.Build( ), node => node.Payload is PenFeelVisual ).Payload );
        var stop = PenFeelLayout.Stop( feel.Panel, section ).Center;

        s.Press( stop.X, stop.Y ).Release( );

        Assert.Equal( drawing, s.App.State.Config.Drawing );
        Assert.Equal( smoothing, s.Session.Tools.SmoothingPasses );
        Assert.Equal( s.App.UiText.Capture.QuestionFinishFirst, s.App.State.Notices.Text );
        Assert.DoesNotContain( s.Effects, effect => effect is SaveConfiguration );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ChangingMarkStyleKeepsThePresetsOriginalToolsWhenClickedAfterEscape( bool editWidth )
    {
        var s = Scenario.Start( new AppConfig { Toolbar = new( ) { Scale = 1 } }, size: new( 1920, 1080 ) );
        var original = s.Session.Tools;
        var preset = s.App.State.StyleLibrary.Presets[0].Id;
        s.Command( CommandNames.ChooseStylePreset, preset );
        var chosen = s.Session.Tools;
        var question = Open( s, QuestionTarget.Screen );

        if ( editWidth )
        {
            var edit = Assert.IsType<StyleEditSession>( s.App.BeginStyleEdit( ) );
            edit.Preview( "width", new PropertyValue.Number( 12 ) );
            edit.Commit( );
        }
        else
        {
            s.Command( CommandNames.SetColorBlue );
        }

        Assert.NotEqual( chosen.StyleFor( Tool.Pen ), s.Session.Tools.StyleFor( Tool.Pen ) );
        s.Key( TestKeys.Escape );
        Assert.IsType<QuestionResult.Cancel>( question.Result );
        s.App.EndScreenQuestion( question );
        Assert.Equal( chosen, s.Session.Tools );
        ClickQuestionWidget( s, "toolbar:overflow" );
        ClickQuestionWidget( s, "toolbar-popup:presets" );
        ClickQuestionWidget( s, $"toolbar-popup:{preset}" );

        Assert.Null( s.App.State.StyleLibrary.ChosenPreset );
        Assert.Equal( original, s.Session.Tools );
    }

    [Fact]
    public void SettingsReloadUpdatesTheRealToolsAfterEscape( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.SetColorBlue );

        var pen = s.Session.Tools.StyleFor( Tool.Pen );
        var config = s.App.State.Config;
        var drawing = config.Drawing with { FontSize = 30, SmoothingPasses = 5, EraserShape = DefaultEraserShape.Rectangle };
        var question = Open( s, QuestionTarget.Screen );
        s.Command( CommandNames.SetColorGreen );

        s.App.ApplyConfiguration( config with { Drawing = drawing } );
        Assert.Equal( drawing.FontSize, s.Session.Tools.Text.Size );
        Assert.Equal( drawing.SmoothingPasses, s.Session.Tools.SmoothingPasses );
        s.Key( TestKeys.Escape );
        s.App.EndScreenQuestion( question );

        Assert.IsType<QuestionResult.Cancel>( question.Result );
        Assert.Equal( drawing.FontSize, s.Session.Tools.Text.Size );
        Assert.Equal( drawing.SmoothingPasses, s.Session.Tools.SmoothingPasses );
        Assert.Equal( EraserShape.Rectangle, s.App.State.EraserShape );
        Assert.Equal( pen, s.Session.Tools.StyleFor( Tool.Pen ) );
    }

    private static void ClickQuestionWidget( Scenario s, string owner )
    {
        var point = Assert.Single( s.App.Build( ), node => node.Key.Owner == owner ).Bounds.Center;

        s.Press( point.X, point.Y ).Release( );
    }
}
