using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class HighlightRingSizeTests
{
    private const string RingProperty = "highlight-ring-size";

    [Theory]
    [InlineData( 1280 )]
    [InlineData( 480 )]
    public void TheToolbarReplacesPenStylesWithACompactPixelSlider( int width )
    {
        var s = Scenario.Start( size: new( width, 800 ) ).Move( 240, 300 );
        var before = s.Session.Tools;

        s.Command( CommandNames.ToggleHighlightPointer );

        var slider = RingSlider( s );
        var visual = Assert.IsType<WidgetVisual>( slider.Payload );
        Assert.Equal( "48 px", Assert.IsType<SliderVisual>( visual.Slider ).Readout );
        Assert.True( Assert.IsType<SliderVisual>( visual.Slider ).Compact );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "toolbar:width" );
        Assert.Same( before, s.Session.Tools );

        s.Command( CommandNames.ToggleHighlightPointer ).Key( "+" );
        Assert.NotEqual( before.StyleFor( Tool.Pen ).Width, s.Session.Tools.StyleFor( Tool.Pen ).Width );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "toolbar:width" );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
    }

    [Theory]
    [InlineData( 48, "+", 56 )]
    [InlineData( 48, "-", 40 )]
    [InlineData( 157, "+", 160 )]
    [InlineData( 19, "-", 16 )]
    public void ThicknessKeysStepAndClampTheRingWithoutChangingThePen( float initial, string key, float expected )
    {
        var s = Highlight( initial );
        var tools = s.Session.Tools;

        s.Key( key );

        Assert.Same( tools, s.Session.Tools );
        Assert.Equal( expected, s.App.State.Config.ClickHighlight.Radius );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        var ring = Assert.Single( Rings( s ) );
        Assert.Equal( new Point2( 400, 300 ), ring.Position );
        Assert.Equal( expected / 4, ring.Radius );
        Assert.Equal( $"Highlight ring size: {expected} px", s.App.State.Notices.Text );
    }

    [Fact]
    public void WheelThicknessAndRepeatedKeysRefreshOnePreviewAndSkipClampedChanges( )
    {
        var s = Highlight( 136 );
        var tools = s.Session.Tools;

        s.Scroll( 1, Modifiers.Ctrl ).Key( "+" ).Key( "+", repeat: true ).Key( "+", repeat: true );

        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        Assert.Equal( 160, s.App.State.Config.ClickHighlight.Radius );
        Assert.Equal( 40, Assert.Single( Rings( s ) ).Radius );
        Assert.Same( tools, s.Session.Tools );
    }

    [Fact]
    public void AToolbarDragPreviewsUntilReleaseAndSavesOneFinalRadius( )
    {
        var s = Highlight( 48 );
        var tools = s.Session.Tools;
        var track = Slider.CompactTrack( RingSlider( s ).Bounds );

        s.Press( track.Left, track.Top ).Move( track.Center.X, track.Top );

        Assert.Equal( "88 px", RingReadout( s ) );
        Assert.Equal( 48, s.App.State.Config.ClickHighlight.Radius );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        Assert.Empty( Rings( s ) );

        s.Move( track.Right, track.Top ).Release( );

        Assert.Equal( 160, Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config.ClickHighlight.Radius );
        Assert.Equal( 160, s.App.State.Config.ClickHighlight.Radius );
        Assert.Same( tools, s.Session.Tools );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ASliderDraggedOntoTheCanvasFadesAfterReleaseWithoutAnotherMove( bool returnToToolbar )
    {
        var s = Highlight( 48 );
        var track = Slider.CompactTrack( RingSlider( s ).Bounds );
        var canvas = new Point2( track.Right, 300 );
        var duration = s.App.State.Config.ClickHighlight.DurationMs;

        s.Press( track.Center.X, track.Top ).Move( canvas.X, canvas.Y );
        if ( returnToToolbar )
        {
            s.Move( canvas.X, track.Top );
        }

        s.Release( );
        Assert.Equal( canvas, Assert.Single( Rings( s ) ).Position );
        s.Advance( duration / 2 );
        Assert.True( Assert.Single( Rings( s ) ).Opacity < 1 );
        s.Advance( duration );
        Assert.Empty( Rings( s ) );
    }

    [Theory]
    [InlineData( 48, 56, false )]
    [InlineData( 160, 160, false )]
    [InlineData( 48, 56, true )]
    [InlineData( 160, 160, true )]
    public void ASizeStepLeavesAnUnfinishedCropOpen( float initial, float radius, bool useToolbar )
    {
        var config = new AppConfig { ClickHighlight = new( ) { Radius = initial } };
        var s = Scenario
            .Start( config, session: ImageEditingTests.ImageSession( ) )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.ToggleHighlightPointer )
            .Command( CommandNames.CropImage );

        var grip = Assert.Single( s.App.Build( ), node => node.Key.Owner == "image-crop:nw" ).Bounds.Center;
        s.Press( grip.X, grip.Y ).Move( grip.X + 50, grip.Y + 25 ).Release( );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "image-crop:cut-away" );
        var before = s.Scene;
        var notice = s.App.State.Notices.Text;

        if ( useToolbar )
        {
            var chip = Slider.CompactEntry( RingSlider( s ).Bounds ).Center;
            s.Move( chip.X, chip.Y ).Scroll( 1 );
        }
        else
        {
            s.Key( "+" );
        }

        Assert.Contains( s.Surfaces, surface => surface == "image-crop" );
        Assert.Same( before, s.Scene );
        Assert.Equal( 0, s.UndoCount );
        Assert.Equal( radius, s.App.State.Config.ClickHighlight.Radius );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        if ( initial == radius )
        {
            Assert.Equal( notice, s.App.State.Notices.Text );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void FourQuarterNotchesMakeOneEightPixelStep( bool useToolbar )
    {
        var s = Highlight( 48 );
        if ( useToolbar )
        {
            var entry = Slider.CompactEntry( RingSlider( s ).Bounds ).Center;
            s.Move( entry.X, entry.Y );
        }

        for ( var part = 0; part < 3; part++ )
        {
            s.Scroll( 0.25f, source: ScrollSource.Finger );
        }

        Assert.Equal( 48, s.App.State.Config.ClickHighlight.Radius );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        s.Scroll( 0.25f, source: ScrollSource.Finger );

        Assert.Equal( 56, s.App.State.Config.ClickHighlight.Radius );
        s.Scroll( 2 );

        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        Assert.Equal( 72, s.App.State.Config.ClickHighlight.Radius );
    }

    [Fact]
    public void MoreStylesOffersTheSameControlWhenTheStripIsTooNarrow( )
    {
        var s = Scenario.Start( size: new( 184, 800 ) ).Command( CommandNames.ToggleHighlightPointer );
        var more = Assert.Single( s.App.Build( ), node => node.Key.Owner == "toolbar:style-more" ).Bounds.Center;
        s.Press( more.X, more.Y ).Release( );

        var slider = Assert.Single( s.App.Build( ), node => node.Key.Owner == "toolbar-popup:" + RingProperty );
        var entry = Slider.Entry( slider.Bounds ).Center;
        s.Move( entry.X, entry.Y ).Scroll( 1 );

        Assert.Equal( 56, s.App.State.Config.ClickHighlight.Radius );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == slider.Key.Owner && node.Payload is WidgetVisual { Slider.Readout: "56 px" } );
    }

    [Fact]
    public void BothRingSourcesUseTheSavedSizeAfterReload( )
    {
        var s = Highlight( 48 ).Key( "+" ).Advance( HighlightRingSaveTests.QuietMs );
        var saved = Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config;
        s.App.ApplyConfiguration( saved with { Drawing = saved.Drawing with { FontSize = 30 } } );
        s.Advance( saved.ClickHighlight.DurationMs );

        s.Press( 400, 300 ).Release( );
        Assert.Equal( 14, Assert.Single( Rings( s ) ).Radius );
        s
            .Advance( saved.ClickHighlight.DurationMs )
            .Command( CommandNames.ToggleHighlightPointer )
            .Command( CommandNames.ToggleClickHighlights )
            .Press( 450, 300 )
            .Release( );

        Assert.Equal( 14, Assert.Single( Rings( s ) ).Radius );
    }

    [Fact]
    public void ACancelledSizePreviewRestoresTheAuthoredRadius( )
    {
        var s = Highlight( 48 );
        var edit = Assert.IsType<StyleEditSession>( s.App.BeginStyleEdit( StyleTarget.HighlightRing ) );
        Assert.True( edit.Preview( RingProperty, new PropertyValue.Number( 96 ) ) );
        Assert.Equal( 24, Assert.Single( Rings( s ) ).Radius );

        edit.Cancel( );

        Assert.Equal( "48 px", RingReadout( s ) );
        Assert.Empty( Rings( s ) );
        Assert.Null( s.App.State.Notices.Text );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
    }

    [Fact]
    public void TextBeingTypedKeepsItsStyleTarget( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.EnterTextMode )
            .Press( 400, 300 )
            .Release( )
            .Text( "Text" )
            .Key( "Enter" )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.ToggleHighlightPointer )
            .Command( CommandNames.EditSelectionText );

        Assert.Equal( PresentationMode.Highlight, s.App.PresentationMode );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "toolbar:font" );
        var edit = Assert.IsType<StyleEditSession>( s.App.BeginStyleEdit( ) );

        Assert.Equal( StyleTarget.TypedText, edit.Target );
        Assert.True( edit.Preview( "fontSize", new PropertyValue.Number( 43 ) ) );
        edit.Commit( );
        s.Key( "Enter" );

        Assert.Equal( 43, Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).TextStyle.Size );
        Assert.Equal( 48, s.App.State.Config.ClickHighlight.Radius );
    }

    [Fact]
    public void AnExplicitSelectionCanStillBeStyledInHighlightMode( )
    {
        var s = Scenario.StartCanvas( ).Press( 200, 200 ).Move( 250, 230 ).Release( )
            .Command( CommandNames.EnterSelectMode ).Command( CommandNames.SelectAllObjects ).Command( CommandNames.ToggleHighlightPointer );
        var edit = Assert.IsType<StyleEditSession>( s.App.BeginStyleEdit( StyleTarget.Selection ) );

        Assert.True( edit.Preview( "width", new PropertyValue.Number( 12 ) ) );
        edit.Commit( );

        Assert.Equal( 12, Assert.Single( s.Scene.Shapes ).Style.Width );
        s.Key( "+" );

        Assert.Equal( 12, Assert.Single( s.Scene.Shapes ).Style.Width );
        Assert.Equal( 56, s.App.State.Config.ClickHighlight.Radius );
    }

    private static Scenario Highlight( float radius ) => Scenario.Start( new( ) { ClickHighlight = new( ) { Radius = radius } }, size: new( 1280, 800 ) )
        .Move( 400, 300 )
        .Command( CommandNames.ToggleHighlightPointer );

    private static DisplayNode RingSlider( Scenario s ) => Assert.Single( s.App.Build( ), node => node.Key.Owner == "toolbar:" + RingProperty );

    private static string RingReadout( Scenario s ) => Assert.IsType<SliderVisual>( Assert.IsType<WidgetVisual>( RingSlider( s ).Payload ).Slider ).Readout;

    private static IEnumerable<PresentationVisual> Rings( Scenario s ) => s.App
        .Build( )
        .Select( node => node.Payload )
        .OfType<PresentationVisual>( )
        .Where( visual => visual.Kind == PresentationKind.Click );
}
