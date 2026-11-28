using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class InterfaceLanguageRegressionTests
{
    [Fact]
    public void TheCompactSliderEditorCarriesTheSelectedPixelUnitToThePainter( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ), uiText: PseudoLocale.Text );
        var bounds = s.App
            .Build( )
            .Single( node => node.Key.Owner == "toolbar:width" ).Bounds;

        var entry = Slider.CompactEntry( bounds ).Center;
        s.Press( entry.X, entry.Y );
        s.Release( );
        var payloads = s.App
            .Build( )
            .Select( node => node.Payload )
            .OfType<ValueEntryVisual>( );

        var visual = Assert.Single( payloads );
        Assert.Equal( "[!! px !!]", visual.Unit );
        InterfaceLanguageSurfaceTests.AssertTranslated( s );
    }

    [Fact]
    public void ReviewInstructionsFollowLanguageWhileCompletedErrorsStayAsReceived( )
    {
        var s = Scenario.Start( );
        s.Command( CommandNames.ReviewCanvasPng );
        s.Complete( Assert.Single( s.Effects.OfType<StartReviewPreparation>( ) ),
            new ReviewImage( new byte[] { 1 }, new byte[] { 2 }, 400, 300, new DiagnosticWorkerNotice( "Canvas" ) ) );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        Assert.Equal( PseudoLocale.Text.Capture.EnterCtrlCCopyCtrlSSaveRReset, Footer( s ) );
        s.Key( TestKeys.CtrlC );
        var delivery = Assert.Single( s.Effects.OfType<DeliverReview>( ) );
        s.Complete( delivery, delivery.Fail( "Delivery failed" ) );
        Assert.Equal( "Delivery failed", Footer( s ) );
        s.App.ApplyConfiguration( s.App.State.Config, UiText.English );
        Assert.Equal( "Delivery failed", Footer( s ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void PendingReviewInstructionsFollowTheCurrentLanguage( bool cancel )
    {
        var s = Scenario.Start( );
        s.Command( CommandNames.ReviewCanvasPng );
        s.Complete( Assert.Single( s.Effects.OfType<StartReviewPreparation>( ) ),
            new ReviewImage( new byte[] { 1 }, new byte[] { 2 }, 400, 300, new DiagnosticWorkerNotice( "Canvas" ) ) );
        s.Key( TestKeys.CtrlC );
        if ( cancel )
        {
            s.Key( TestKeys.Escape );
        }

        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        var text = PseudoLocale.Text.Capture;
        Assert.Equal( cancel ? text.CancellationRequestedAwaitingDeliveryOutcome : text.DeliveringEscapeRequestsCancellation, Footer( s ) );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void PresetNoticesTranslateTheirToolAndUnit( bool save )
    {
        var s = Scenario.Start( uiText: PseudoLocale.Text );
        s.Command( CommandNames.EnterRectangleMode );
        s.Command( PresetSlotCommands.Save( 1 ) );
        if ( !save )
        {
            s.Command( PresetSlotCommands.Apply( 1 ) );
        }

        Assert.Contains( "[!! Rëctånglë !!]", s.App.State.Notices.Text );
        Assert.Contains( "6 px !!] !!]", s.App.State.Notices.Text );
    }

    [Fact]
    public void ASecondRecognitionRequestRefusesInTheCurrentLanguage( )
    {
        var s = Scenario.Start( uiText: PseudoLocale.Text );
        s.Command( CommandNames.CopyTextFromScreen );
        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        var pixels = new AssetId( new string( 'd', 64 ) );
        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( pixels, true ), new byte[] { 1 } ) );
        s.Press( 100, 120 );
        s.Move( 300, 200 );
        s.Release( );
        Assert.Single( s.Effects.OfType<RecognizeText>( ) );
        s.Command( CommandNames.CopyTextFromScreen );
        Assert.Equal( "[!! Tëxt rëcognition is ålrëådy running !!]", s.App.State.Notices.Text );
    }

    [Fact]
    public void CompletingASampleWithTheButtonHeldDoesNotCancelIt( )
    {
        var s = Scenario.Start( uiText: PseudoLocale.Text );
        s.Command( CommandNames.PickScreenColor );
        s.Press( 400, 300 );
        var request = Assert.Single( s.Effects.OfType<SampleScreen>( ) );
        s.Complete( request, new Rgba( 1, 2, 3 ) );
        Assert.DoesNotContain( TestSurfaceNames.Eyedropper, s.Surfaces );
        Assert.DoesNotContain( s.Effects, effect => effect is CancelOperation );
        Assert.Equal( new Rgba( 1, 2, 3 ), s.Session.Tools.StyleFor( Tool.Pen ).Stroke );
        Assert.Equal( "[!! Pickëd #010203 !!]", s.App.State.Notices.Text );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.ColorSample ) );
        s.Release( );
    }

    [Fact]
    public void AnUnchangedLanguageReloadDoesNotCancelAPendingSample( )
    {
        var s = Scenario.Start( uiText: PseudoLocale.Text );
        s.Command( CommandNames.PickScreenColor );
        s.Press( 400, 300 );
        var request = Assert.Single( s.Effects.OfType<SampleScreen>( ) );
        var reloaded = s.App.ApplyConfiguration( s.App.State.Config );
        Assert.DoesNotContain( reloaded.Effects, effect => effect is CancelOperation );
        Assert.Contains( TestSurfaceNames.Eyedropper, s.Surfaces );
        s.Complete( request, new Rgba( 1, 2, 3 ) );
        Assert.Equal( new Rgba( 1, 2, 3 ), s.Session.Tools.StyleFor( Tool.Pen ).Stroke );
        Assert.Equal( "[!! Pickëd #010203 !!]", s.App.State.Notices.Text );
        s.Release( );
    }

    private static string Footer( Scenario s )
    {
        var node = s.App
            .Build( )
            .Single( node => node.Key.Owner == "review:status" );

        return (( WidgetVisual ) node.Payload).Label;
    }
}
