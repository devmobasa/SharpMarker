using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class InterfaceLanguagePickerLifecycleTests
{
    [Theory]
    [InlineData( TestSurfaceNames.Picker )]
    [InlineData( "pen-feel" )]
    [InlineData( "fonts" )]
    [InlineData( "shortcut-capture" )]
    [InlineData( TestSurfaceNames.Eyedropper )]
    public void PickerFamiliesCloseAndReopenWithNewText( string id )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        s.App.ConfigureFonts( new( [new( "Sans" )] ) );
        Open( s, id );
        var before = s.App.State.Surfaces.Items.Single( surface => surface.Id.Value == id );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        Assert.DoesNotContain( before, s.App.State.Surfaces.Items );
        Assert.Null( s.App.Router.Captured );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.ColorSample ) );
        Open( s, id );
        Assert.Contains( id, s.Surfaces );
        InterfaceLanguageSurfaceTests.AssertTranslated( s );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AClosedEyedropperCannotApplyALateSampleToTheNewPicker( bool fromPicker )
    {
        var s = Scenario.Start( );
        if ( fromPicker )
        {
            s.App.OpenColorPicker( );
            s.App.BeginEyedropper( );
        }
        else
        {
            s.Command( CommandNames.PickScreenColor );
        }

        s.Press( 400, 300 );
        var request = Assert.Single( s.Effects.OfType<SampleScreen>( ) );
        var color = s.Session.Tools.StyleFor( Tool.Pen ).Stroke;
        var changed = s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        Assert.Single( changed.Effects.OfType<CancelOperation>( ), cancel => cancel.Operation == request.Operation );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.ColorSample ) );
        s.Release( ).Command( CommandNames.PickScreenColor );
        s.Complete( request, new Rgba( 1, 2, 3 ) );
        Assert.Equal( color, s.Session.Tools.StyleFor( Tool.Pen ).Stroke );
        Assert.Contains( TestSurfaceNames.Eyedropper, s.Surfaces );
        InterfaceLanguageSurfaceTests.AssertTranslated( s );
    }

    [Fact]
    public void DocumentCropKeepsItsEditAndRefreshesItsChromeHint( )
    {
        var s = Scenario.Start( session: ImageEditingTests.ImageSession( ) )
            .Command( CommandNames.EnterSelectMode ).Command( CommandNames.SelectAllObjects ).Command( CommandNames.CropImage );

        var before = s.App.State.Surfaces.Items.Single( surface => surface.Id.Value == "image-crop" );
        var document = s.Session.Document;
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        Assert.Contains( before, s.App.State.Surfaces.Items );
        Assert.Same( document, s.Session.Document );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "[!! Crop · Entër åppliës · Escåpë cåncëls !!]" } );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( "image-crop", s.Surfaces );
        Assert.Same( document, s.Session.Document );
    }

    [Fact]
    public void RegionPickerClosesAndReopensFromANewCapture( )
    {
        var s = Scenario.Start( new( ) { Capture = new( ) { RegionReview = false } }, size: new( 1920, 1080 ) );
        s.App.DirectCapture = true;
        Pick( s );
        var old = s.App.State.Surfaces.Items.Single( surface => surface.Id.Value == TestSurfaceNames.RegionPicker );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        Assert.DoesNotContain( old, s.App.State.Surfaces.Items );
        Pick( s );
        Assert.Contains( TestSurfaceNames.RegionPicker, s.Surfaces );
        InterfaceLanguageSurfaceTests.AssertTranslated( s );
    }

    /// <summary>A switch while the picker still waits for its freeze ends that freeze, so a reopened picker cannot take the old pixels.</summary>
    [Fact]
    public void ARegionPickerWaitingForItsFreezeEndsItAndAReopenedPickerAsksAfresh( )
    {
        var s = Scenario.Start( new( ) { Capture = new( ) { RegionReview = false } }, size: new( 1920, 1080 ) );
        s.App.DirectCapture = true;
        s.Command( CommandNames.CaptureSelection );
        var waiting = s.Effects
            .OfType<CaptureBackground>( )
            .Last( );

        var switched = s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );

        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Contains( switched.Effects.OfType<CancelOperation>( ), cancel => cancel.Operation == waiting.Operation );
        Assert.Contains( new SetCursor( "default" ), switched.Effects );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.ZoomFreeze ) );

        s.Command( CommandNames.CaptureSelection );
        var fresh = s.Effects
            .OfType<CaptureBackground>( )
            .Last( );

        Assert.NotEqual( waiting.Operation, fresh.Operation );
        s.Complete( waiting, new FrozenCaptured( s.Scene.Id, new( new AssetId( new string( 'd', 64 ) ), true ), new byte[] { 1 } ) );
        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Contains( TestSurfaceNames.RegionPicker, s.Surfaces );
        InterfaceLanguageSurfaceTests.AssertTranslated( s );
    }

    [Fact]
    public void AVisibleTipResolvesItsCurrentCommandAndRetainsItsKeycap( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        s.App.ConfigureOnboarding( new( ) { Tour = TourProgress.Completed } );
        for ( var run = 0; run < 3; run++ )
        {
            s.Press( 300, 500 ).Move( 360, 540 ).Move( 420, 560 ).Release( );
            InterfaceLanguageSurfaceTests.Click( s, "toolbar:edit.undo" );
        }

        var before = s.App.State.Surfaces.Items.Single( surface => surface.Id.Value == "shortcut-tip" );
        Assert.Contains( "Tip: Ctrl+Z runs Undo", s.DisplayText( ) );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        Assert.Contains( before, s.App.State.Surfaces.Items );
        Assert.Contains( "[!! Tip: Ctrl+Z runs [!! Undo !!] !!]", s.DisplayText( ) );
        InterfaceLanguageSurfaceTests.AssertTranslated( s );
    }

    [Fact]
    public void ClipboardCompletionUsesTheLanguageAtCompletion( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) ).Command( CommandNames.SaveCanvasPng );
        s.Complete( Assert.Single( s.Effects.OfType<ExportCanvas>( ) ), new OperationMessage( "Saved sample.png", SavedPath: "/sample.png" ) );
        InterfaceLanguageSurfaceTests.Click( s, "saved:copy" );
        var request = Assert.Single( s.Effects.OfType<ClipboardWrite>( ) );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        s.Complete( request, new OperationMessage( "" ) );
        Assert.Equal( "[!! Påth copiëd !!]", s.App.State.Notices.Text );
    }

    private static void Open( Scenario s, string id )
    {
        switch ( id )
        {
            case "eyedropper":
                s.Command( CommandNames.PickScreenColor );

                break;
            case "picker":
                InterfaceLanguageSurfaceTests.Click( s, "toolbar:picker" );

                break;
            case "pen-feel":
                s.Command( CommandNames.EnterPenMode );
                InterfaceLanguageSurfaceTests.Click( s, "toolbar:pen-feel" );

                break;
            case "fonts":
                s.Command( CommandNames.EnterTextMode ).Command( CommandNames.OpenFontPicker );

                break;
            case "shortcut-capture":
                if ( s.Surfaces.Contains( TestSurfaceNames.Palette ) )
                {
                    s.Key( TestKeys.Escape );
                }

                s.Command( CommandNames.OpenCommandPalette ).Text( "undo" ).Key( TestKeys.CtrlE );

                break;
        }
    }

    private static void Pick( Scenario s )
    {
        s.Command( CommandNames.CaptureSelection );
        var request = s.Effects.OfType<CaptureBackground>( ).Last( );
        var pixels = new AssetId( new string( 'e', 64 ) );
        s.Complete( request, new FrozenCaptured( s.Scene.Id, new( pixels, true ), new byte[] { 1 } ) );
    }
}
