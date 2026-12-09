using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class OnboardingTests
{
    [Theory]
    [InlineData( "Y" )]
    [InlineData( "N" )]
    public void ABackgroundAnswerStopsStepUndoBeforeTheNextPressAnswersTheCard( string answer )
    {
        var s = BackgroundCard( );
        Draw( s );
        Draw( s );
        s.Command( CommandNames.UndoAllDelayed )
            .Advance( 600 );

        Assert.Single( s.Scene.Shapes );
        Assert.NotNull( Card( s ) );

        s.Key( answer )
            .Key( answer, pressed: false )
            .Advance( 2000 );

        Assert.Single( s.Scene.Shapes );
        Assert.Empty( s.Effects.OfType<SetupBackgroundMode>( ) );
        Assert.NotNull( Card( s ) );
        Assert.False( Saved( s ).BackgroundAnswered );

        s.Key( answer );

        Assert.Equal( "Wayscriber is ready", Card( s )!.Title );
        Assert.True( Saved( s ).BackgroundAnswered );
        Assert.Equal( answer == "Y" ? 1 : 0, s.Effects.OfType<SetupBackgroundMode>( ).Count( ) );
    }

    [Theory]
    [InlineData( "Y" )]
    [InlineData( "N" )]
    public void AFocusedToolbarKeepsTheBackgroundAnswerKeys( string answer )
    {
        var s = BackgroundCard( )
            .Command( CommandNames.FocusToolbar );

        Assert.NotNull( Card( s ) );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Focused: true } );

        s.Key( answer )
            .Key( answer, pressed: false );

        Assert.Empty( s.Effects.OfType<SetupBackgroundMode>( ) );
        Assert.NotNull( Card( s ) );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Focused: true } );
    }

    [Theory]
    [InlineData( "Y" )]
    [InlineData( "N" )]
    public void AHeldEraserKeepsTheBackgroundAnswerKeysUntilReleased( string answer )
    {
        var s = BackgroundCard( )
            .Key( "StylusSecondary" );

        Assert.Equal( Tool.Eraser, s.Session.Tools.CurrentTool );
        Assert.NotNull( Card( s ) );

        s.Key( answer )
            .Key( answer, pressed: false );

        Assert.Empty( s.Effects.OfType<SetupBackgroundMode>( ) );
        Assert.NotNull( Card( s ) );

        s.Key( "StylusSecondary", pressed: false )
            .Key( answer );

        Assert.True( Saved( s ).BackgroundAnswered );
        Assert.Equal( answer == "Y" ? 1 : 0, s.Effects.OfType<SetupBackgroundMode>( ).Count( ) );
    }

    [Theory]
    [InlineData( CommandNames.EnterTextMode, "Y" )]
    [InlineData( CommandNames.EnterTextMode, "N" )]
    [InlineData( CommandNames.OpenCommandPalette, "Y" )]
    [InlineData( CommandNames.OpenCommandPalette, "N" )]
    [InlineData( CommandNames.ToggleHelp, "Y" )]
    [InlineData( CommandNames.ToggleQuickHelp, "Y" )]
    [InlineData( CommandNames.ToggleRadialMenu, "Y" )]
    [InlineData( CommandNames.RecordScreen, "Y" )]
    public void HigherInputStatesKeepTheBackgroundAnswerKeys( string command, string answer )
    {
        var s = BackgroundCard( )
            .Command( command );

        if ( command == CommandNames.EnterTextMode )
        {
            s.Press( 300, 500 )
                .Release( )
                .Text( "draft" );

            Assert.True( s.App.Router.AcceptsText );
        }
        else if ( command != CommandNames.RecordScreen )
        {
            Assert.Null( Card( s ) );
        }

        s.Key( answer )
            .Key( answer, pressed: false );

        Assert.Empty( s.Effects.OfType<SetupBackgroundMode>( ) );
        Assert.DoesNotContain( s.Effects.OfType<SaveOnboarding>( ), save => save.Document.BackgroundAnswered );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void PickersKeepTheBackgroundAnswerKeys( bool colour )
    {
        var s = BackgroundCard( );
        if ( colour )
        {
            s.App.OpenColorPicker( );
        }
        else
        {
            s.App.DirectCapture = true;
            s.Command( CommandNames.CaptureSelection );
            Assert.Contains( TestSurfaceNames.RegionPicker, s.Surfaces );
        }

        Assert.Null( Card( s ) );
        s.Key( "Y" )
            .Key( "Y", pressed: false )
            .Key( "N" );

        Assert.Empty( s.Effects.OfType<SetupBackgroundMode>( ) );
        Assert.DoesNotContain( s.Effects.OfType<SaveOnboarding>( ), save => save.Document.BackgroundAnswered );
    }

    [Fact]
    public void AContextMenuKeepsTheBackgroundAnswerKeys( )
    {
        var s = BackgroundCard( );
        ContextSurfaceTests.RightClick( s, new( 300, 500 ) );
        Assert.Contains( TestSurfaceNames.Menu, s.Surfaces );
        Assert.Null( Card( s ) );

        s.Key( "Y" )
            .Key( "Y", pressed: false )
            .Key( "N" );

        Assert.Empty( s.Effects.OfType<SetupBackgroundMode>( ) );
        Assert.DoesNotContain( s.Effects.OfType<SaveOnboarding>( ), save => save.Document.BackgroundAnswered );
    }

    [Fact]
    public void AModalCaptureConfirmationKeepsTheBackgroundAnswerKeys( )
    {
        var s = BackgroundCard( )
            .Command( CommandNames.ReviewCanvasPng );

        var preparation = Assert.Single( s.Effects.OfType<StartReviewPreparation>( ) );
        s.Complete( preparation, new ReviewImage( new byte[] { 1 }, new byte[] { 2 }, 400, 300, new DiagnosticWorkerNotice( "Canvas" ) ) );
        Assert.Contains( TestSurfaceNames.Review, s.Surfaces );
        Assert.Null( Card( s ) );

        s.Key( "Y" )
            .Key( "Y", pressed: false )
            .Key( "N" );

        Assert.Empty( s.Effects.OfType<SetupBackgroundMode>( ) );
        Assert.DoesNotContain( s.Effects.OfType<SaveOnboarding>( ), save => save.Document.BackgroundAnswered );
        Assert.Contains( TestSurfaceNames.Review, s.Surfaces );
    }

    [Fact]
    public void PassthroughKeepsTheBackgroundAnswerKeys( )
    {
        var s = BackgroundCard( );
        s.App.PassthroughSupported = true;
        s.Command( CommandNames.TogglePassthrough );
        Assert.Equal( ChromeMode.Passthrough, s.App.State.ChromeMode );
        Assert.Null( Card( s ) );

        s.Key( "Y" )
            .Key( "Y", pressed: false )
            .Key( "N" );

        Assert.Empty( s.Effects.OfType<SetupBackgroundMode>( ) );
        Assert.DoesNotContain( s.Effects.OfType<SaveOnboarding>( ), save => save.Document.BackgroundAnswered );
        Assert.Equal( ChromeMode.Passthrough, s.App.State.ChromeMode );
    }

    [Fact]
    public void ARecordingKeepsTheBackgroundAnswerKeys( )
    {
        var s = BackgroundCard( )
            .Command( CommandNames.RecordScreen );

        var start = s.App
            .Build( )
            .Single( node => node.Payload is WidgetVisual { Label: "Start" } );

        Click( s, start.Bounds );
        s.Complete( Assert.Single( s.Effects.OfType<StartScreenRecording>( ) ), new RecordingBegun( ) );
        Assert.Equal( ChromeMode.Recording, s.App.State.ChromeMode );
        Assert.Null( Card( s ) );

        s.Key( "Y" )
            .Key( "Y", pressed: false )
            .Key( "N" );

        Assert.Empty( s.Effects.OfType<SetupBackgroundMode>( ) );
        Assert.DoesNotContain( s.Effects.OfType<SaveOnboarding>( ), save => save.Document.BackgroundAnswered );
        Assert.Equal( RecordingPhase.Recording, s.App.State.Recording );
    }

    [Fact]
    public void ACanvasGestureKeepsTheBackgroundAnswerKeys( )
    {
        var s = BackgroundCard( )
            .Press( 300, 500 )
            .Move( 350, 550 );

        Assert.NotNull( s.App.Router.Captured );

        s.Key( "Y" )
            .Key( "Y", pressed: false )
            .Key( "N" )
            .Release( );

        Assert.Empty( s.Effects.OfType<SetupBackgroundMode>( ) );
        Assert.NotNull( Card( s ) );
        Assert.DoesNotContain( s.Effects.OfType<SaveOnboarding>( ), save => save.Document.BackgroundAnswered );
    }

    internal static Scenario BackgroundCard( )
    {
        var s = Scenario.Start( size: Screen );
        s.Effects.AddRange( s.App.ConfigureOnboarding( new( ) { Step = 5 }, offerBackground: true ).Effects );
        Assert.NotNull( Card( s ) );

        return s;
    }
}
