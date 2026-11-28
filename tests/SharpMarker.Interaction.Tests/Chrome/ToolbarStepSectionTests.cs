using SharpMarker.Config;
using SharpMarker.TestSupport;
using static SharpMarker.Interaction.Tests.ToolbarGridSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The Canvas pane's counted history controls use the ordinary command and settings paths.</summary>
public sealed class ToolbarStepSectionTests
{
    [Fact]
    public void TheOpenSectionHasAStableDisplayList( )
    {
        var s = Start( new( ) { Toolbar = new( ) { StepSection = true, StepDelay = true } } );

        GoldenFile.AssertMatches( s.DisplayText( ), nameof( ToolbarStepSectionTests ) );
    }

    [Fact]
    public void TheSwitchesStartOffAndRevealTheirControlsIndependently( )
    {
        var s = Start( );

        Assert.Equal( "Step undo/redo", Visual( s, "step-header" ).Label );
        Assert.False( Visual( s, "step:buttons" ).Checked );
        Assert.False( Visual( s, "step:delay" ).Checked );
        Assert.False( Has( s, "edit.custom-undo" ) );
        Assert.False( Has( s, "step-pace" ) );

        Click( s, "step:delay" );

        Assert.True( Assert.Single( s.Effects.OfType<SaveToolbar>( ) ).Config.StepDelay );
        Assert.True( Has( s, "step-pace" ) );
        Assert.False( Has( s, "edit.custom-undo" ) );
        Click( s, "step:buttons" );
        Assert.True( s
            .Effects.OfType<SaveToolbar>( )
            .Last( ).Config.StepSection );

        Assert.Equal( "Step undo", Visual( s, CommandIds.EditCustomUndo ).Label );
        Assert.Equal( "Step redo", Visual( s, CommandIds.EditCustomRedo ).Label );
        Assert.Equal( "5", Visual( s, "step-undo-count" ).Label );
        Assert.Equal( "5", Visual( s, "step-redo-count" ).Label );

        Click( s, "step:delay" );

        Assert.False( Has( s, "step-pace" ) );
        Assert.True( Has( s, CommandIds.EditCustomUndo ) );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void TheStepButtonRunsItsOwnCommandWithTheEditedCount( bool undo )
    {
        var s = Start( new( ) { Toolbar = new( ) { StepSection = true } }, strokes: 3, open: false );
        if ( !undo )
        {
            s.Command( CommandNames.UndoAll );
        }

        OpenCanvas( s );
        Click( s, undo ? "step:undo-less" : "step:redo-less" );
        Click( s, undo ? "step:undo-less" : "step:redo-less" );
        Click( s, undo ? "step:undo-less" : "step:redo-less" );

        Assert.Equal( 2, undo ? s.App.State.Config.Drawing.CustomUndoSteps : s.App.State.Config.Drawing.CustomRedoSteps );
        Click( s, undo ? CommandIds.EditCustomUndo : CommandIds.EditCustomRedo );
        Assert.DoesNotContain( "toolbar-popup", s.Surfaces );
        Assert.Equal( undo ? "Undoing 0 of 2 · any key stops" : "Redoing 0 of 2 · any key stops", s.App.State.Notices.Text );
        s
            .Advance( 600 )
            .Advance( 600 )
            .Advance( 600 );

        Assert.Equal( undo ? 1 : 2, s.Scene.Shapes.Length );
    }

    [Theory]
    [InlineData( true, 1, "step:undo-less", 1 )]
    [InlineData( true, 1, "step:undo-more", 2 )]
    [InlineData( true, 500, "step:undo-more", 500 )]
    [InlineData( true, 500, "step:undo-less", 499 )]
    [InlineData( false, 1, "step:redo-less", 1 )]
    [InlineData( false, 1, "step:redo-more", 2 )]
    [InlineData( false, 500, "step:redo-more", 500 )]
    [InlineData( false, 500, "step:redo-less", 499 )]
    public void SteppersClampAndOnlyChangesWriteTheConfiguration( bool undo, int initial, string id, int expected )
    {
        var s = Start( new( )
        {
            Toolbar = new( ) { StepSection = true },
            Drawing = new( ) { CustomUndoSteps = initial, CustomRedoSteps = initial }
        } );

        Click( s, id );

        Assert.Equal( expected, undo ? s.App.State.Config.Drawing.CustomUndoSteps : s.App.State.Config.Drawing.CustomRedoSteps );
        Assert.Equal( initial, undo ? s.App.State.Config.Drawing.CustomRedoSteps : s.App.State.Config.Drawing.CustomUndoSteps );
        if ( initial == expected )
        {
            Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );

            return;
        }

        var saved = Assert.Single( s.Effects.OfType<SaveConfiguration>( ) );
        Assert.Equal( expected, undo ? saved.Config.Drawing.CustomUndoSteps : saved.Config.Drawing.CustomRedoSteps );
        Assert.Equal( SettingsButton.Settings, saved.FailureButton );
        Assert.Equal( expected.ToString( System.Globalization.CultureInfo.InvariantCulture ),
            Visual( s, undo ? "step-undo-count" : "step-redo-count" ).Label );
    }

    [Fact]
    public void EmptyHistoryDisablesBothCommandsAndReloadUpdatesAnOpenPopup( )
    {
        var s = Start( );
        s.App.ApplyConfiguration( new AppConfig
        {
            Toolbar = new( ) { StepSection = true, StepDelay = true },
            Drawing = new( ) { CustomUndoSteps = 12, CustomRedoSteps = 7, ReplayStepMs = 1200 }
        } );

        Assert.False( Visual( s, CommandIds.EditCustomUndo ).Enabled );
        Assert.False( Visual( s, CommandIds.EditCustomRedo ).Enabled );
        Assert.Equal( "12", Visual( s, "step-undo-count" ).Label );
        Assert.Equal( "7", Visual( s, "step-redo-count" ).Label );
        Assert.Equal( "1.2s", Visual( s, "step-pace" ).Slider!.Readout );
        Assert.Equal( "Nothing to undo", HintOf( s, CommandIds.EditCustomUndo ) );
        Assert.Equal( "Nothing to redo", HintOf( s, CommandIds.EditCustomRedo ) );
        Click( s, CommandIds.EditCustomUndo );
        Assert.Contains( "toolbar-popup", s.Surfaces );

        s.App.ApplyConfiguration( new AppConfig( ) );

        Assert.False( Has( s, CommandIds.EditCustomUndo ) );
        Assert.False( Has( s, "step-pace" ) );
    }

    [Fact]
    public void KeyboardOrderNamesTheStepperAndSpaceAndEnterActivateIt( )
    {
        var s = Start( );
        FocusByTab( s, "step:buttons" );
        s
            .Key( "Space" )
            .Key( "Space", pressed: false );

        FocusByTab( s, "step:undo-less" );

        Assert.Equal( "Decrease Step undo steps", HintOf( s, "step:undo-less" ) );
        s
            .Key( "Enter" )
            .Key( "Enter", pressed: false );

        Assert.Equal( 4, s.App.State.Config.Drawing.CustomUndoSteps );
        s.Key( "Tab" );
        Assert.Equal( "step:undo-more", Focused( s ) );
        s
            .Key( "Space" )
            .Key( "Space", pressed: false );

        Assert.Equal( 5, s.App.State.Config.Drawing.CustomUndoSteps );
        s.Key( "Shift+Tab" );
        Assert.Equal( "step:undo-less", Focused( s ) );
    }

    [Fact]
    public void PaceDragPreviewsAndCommitsOnceAndTypingCanCancelOrClamp( )
    {
        var s = Start( new( ) { Toolbar = new( ) { StepDelay = true } } );
        var bounds = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar-popup:step-pace" )
            .Bounds;

        var track = Slider.Track( bounds, inline: true );
        s.Press( track.Right, track.Top );

        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        Assert.Equal( "5s", Visual( s, "step-pace" ).Slider!.Readout );
        s.Release( );
        Assert.Equal( 5000, Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config.Drawing.ReplayStepMs );

        s.Key( "ArrowLeft" );
        Assert.Equal( 4900, s.App.State.Config.Drawing.ReplayStepMs );
        s
            .Key( "Enter" )
            .Text( "2.3" )
            .Key( "Escape" );

        Assert.Equal( 4900, s.App.State.Config.Drawing.ReplayStepMs );
        s
            .Key( "Enter" )
            .Text( "0" )
            .Key( "Enter" );

        Assert.Equal( 100, s
            .Effects.OfType<SaveConfiguration>( )
            .Last( ).Config.Drawing.ReplayStepMs );

        Assert.Equal( "0.1s", Visual( s, "step-pace" ).Slider!.Readout );
    }

    [Fact]
    public void EscapeDuringAPaceDragCancelsThePreviewAndKeepsCanvasOpen( )
    {
        var s = Start( new( ) { Toolbar = new( ) { StepDelay = true } } );
        var bounds = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar-popup:step-pace" )
            .Bounds;

        var track = Slider.Track( bounds, inline: true );
        s
            .Press( track.Right, track.Top )
            .Key( "Escape" )
            .Release( );

        Assert.Equal( 600, s.App.State.Config.Drawing.ReplayStepMs );
        Assert.Equal( "0.6s", Visual( s, "step-pace" ).Slider!.Readout );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
    }

    [Fact]
    public void TheCommandButtonShowsItsConfiguredKeyInItsTooltip( )
    {
        var config = new AppConfig { Toolbar = new( ) { StepSection = true } };
        config = config with { Keybindings = config.Keybindings.SetItem( new( CommandIds.EditCustomUndo ), ["Ctrl+Alt+U"] ) };
        var s = Start( config, strokes: 1 );

        Assert.Equal( "Ctrl+Alt+U", Visual( s, CommandIds.EditCustomUndo ).Shortcut );
        Assert.Equal( "Step undo · Ctrl+Alt+U", HintOf( s, CommandIds.EditCustomUndo ) );
    }

    private static Scenario Start( AppConfig? config = null, int strokes = 0, bool open = true )
    {
        var s = Scenario.Start( Scenario.StillToolbar( config ), size: new( 1000, 1000 ) );
        for ( var index = 0; index < strokes; index++ )
        {
            s
                .Press( 100, 300 + index * 40 )
                .Move( 200, 310 + index * 40 )
                .Release( );
        }

        if ( open )
        {
            OpenCanvas( s );
        }

        return s;
    }

    private static void OpenCanvas( Scenario s ) => s.App.OpenToolbarMenu( "canvas", new( 400, 50, 440, 84 ) );
}
