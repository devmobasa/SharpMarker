using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>I picks a colour from the screen without the picker, as wayscriber's I does.</summary>
public sealed class ScreenColorPickTests
{
    [Fact]
    public void IPicksAColourFromTheScreenForTheNextDrawingAndRemembersIt( )
    {
        var s = Scenario.Start( );
        var picked = new Rgba( 18, 52, 86 );

        s
            .PressDefaultKey( CommandNames.PickScreenColor, "I" )
            .Key( "I", pressed: false )
            .Press( 390, 310 )
            .Release( );

        var sample = Assert.Single( s.Effects.OfType<SampleScreen>( ) );
        Assert.Equal( new Point2( 390, 310 ), sample.Point );
        s.Complete( sample, picked );
        Assert.DoesNotContain( TestSurfaceNames.Eyedropper, s.Surfaces );
        Assert.Equal( picked, s.Session.Tools.StyleFor( Tool.Pen )
            .Stroke );

        Assert.Equal( picked, s.Session.RecentColors[0] );
        Assert.Equal( "Picked #123456", s.App.State.Notices.Text );
        Assert.Equal( 0, s.UndoCount );
    }

    [Fact]
    public void APickedColourRecoloursTheSelectionAsOneUndoStep( )
    {
        var s = Scenario.Start( );
        s
            .Command( CommandNames.EnterPenMode )
            .Press( 200, 200 )
            .Move( 260, 230 )
            .Release( );

        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var before = s.UndoCount;

        s
            .Key( "I" )
            .Key( "I", pressed: false )
            .Press( 390, 310 )
            .Release( );

        s.Complete( Assert.Single( s.Effects.OfType<SampleScreen>( ) ), new Rgba( 200, 10, 10 ) );

        Assert.Equal( new Rgba( 200, 10, 10 ), Assert.Single( s.Scene.Shapes )
            .Style.Stroke );

        Assert.Equal( before + 1, s.UndoCount );
    }

    [Theory]
    [InlineData( "I" )]
    [InlineData( TestKeys.Escape )]
    public void TheKeyThatStartedItOrEscapeCancelsWithoutAColour( string key )
    {
        var s = Scenario.Start( );
        var tools = s.Session.Tools;

        s
            .Key( "I" )
            .Key( "I", pressed: false );

        Assert.Contains( TestSurfaceNames.Eyedropper, s.Surfaces );
        s.Key( key );

        Assert.DoesNotContain( TestSurfaceNames.Eyedropper, s.Surfaces );
        Assert.Empty( s.Effects.OfType<SampleScreen>( ) );
        Assert.Same( tools, s.Session.Tools );
        Assert.True( s.App.Availability( CommandNames.PickScreenColor )
            .Available );
    }

    /// <summary>A pick cancelled in the desktop's own picker says nothing and takes the request to pick away; a failed one is told.</summary>
    [Theory]
    [InlineData( true, null )]
    [InlineData( false, "Screen colour picking is unavailable" )]
    public void OnlyAFailedPickIsAnnounced( bool cancelled, string? notice )
    {
        var s = Scenario.Start( );
        s
            .Key( "I" )
            .Key( "I", pressed: false )
            .Press( 390, 310 )
            .Release( );

        var sample = Assert.Single( s.Effects.OfType<SampleScreen>( ) );
        s.App.State.Notices.Tell( UiText.English.Capture.PortalColorPurpose );

        s.Complete( sample, cancelled
            ? OperationCompletion<Rgba>.Noted( WorkerNoticeId.OperationCanceled )
            : OperationCompletion<Rgba>.Failed( WorkerNoticeId.ScreenColorUnavailable ) );

        Assert.Equal( notice, s.App.State.Notices.Text );
        Assert.DoesNotContain( TestSurfaceNames.Eyedropper, s.Surfaces );
    }

    [Fact]
    public void WhileTypingITypesAnI( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 150 )
            .Release( )
            .Text( "Not" );

        s.Key( "I", text: "I" );

        Assert.DoesNotContain( TestSurfaceNames.Eyedropper, s.Surfaces );
        Assert.Equal( "NotI", Assert.IsType<TextShape>( s.App.Widgets.TypedShape )
            .Text );
    }

    [Fact]
    public void WithNothingSelectedInSelectItAsksForADrawingFirst( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterSelectMode );

        s.Key( "I" );

        Assert.DoesNotContain( TestSurfaceNames.Eyedropper, s.Surfaces );
        Assert.Equal( "Select a drawing first", s.App.State.Notices.Text );
    }

    [Fact]
    public void WithCaptureDisabledItIsRefused( )
    {
        var s = Scenario.Start( new AppConfig { Capture = new( ) { Enabled = false } } );

        Assert.Equal( RefusalReason.CaptureDisabled, s.App.Availability( CommandNames.PickScreenColor )
            .Reason );

        s.Key( "I" );

        Assert.DoesNotContain( TestSurfaceNames.Eyedropper, s.Surfaces );
    }

    [Fact]
    public void TheHighlighterTakesWayscribersHAndPickColorKeepsI( )
    {
        var s = Scenario.Start( );

        Assert.Contains( s.App.Commands.Bindings( s.App.Commands.Get( CommandNames.EnterHighlighterMode )
            .Id ), binding => binding.Display == "H" );

        Assert.Contains( s.App.Commands.Bindings( s.App.Commands.Get( CommandNames.PickScreenColor )
            .Id ), binding => binding.Display == "I" );
    }
}
