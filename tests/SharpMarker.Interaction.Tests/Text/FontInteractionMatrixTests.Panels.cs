using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class FontInteractionMatrixTests
{
    private static void AddPanels( Dictionary<string, ActiveCase> cases )
    {
        cases.Add( "palette", new( s => s.Command( CommandNames.OpenCommandPalette ), OwnsKeys: true, Surface: TestSurfaceNames.Palette ) );
        cases.Add( "help", new( s => s.Command( CommandNames.ToggleHelp ), Surface: TestSurfaceNames.Help ) );
        cases.Add( "font-picker", new( s => s.Command( CommandNames.OpenFontPicker ), OwnsKeys: true, Surface: "fonts" ) );
        cases.Add( "radial", new( s => s.Command( CommandNames.ToggleRadialMenu ), Surface: TestSurfaceNames.RadialMenu ) );
        cases.Add( "radial-flick", new( s => s
            .Press( 700, 500, button: MouseButton.Middle )
            .Move( 740, 500 ), Refuse: true, Surface: TestSurfaceNames.RadialMenu ) );

        cases.Add( "properties", new( s => s.Command( CommandNames.OpenSelectionProperties ), Surface: TestSurfaceNames.Properties ) );
        cases.Add( "menu", new( s => s
            .Press( 1000, 700, button: MouseButton.Right )
            .Release( button: MouseButton.Right ), OwnsKeys: true, Surface: TestSurfaceNames.Menu ) );

        cases.Add( "toolbar-popup",
            new( s => s.App.OpenToolbarMenu( "overflow", new( 200, 100, 240, 130 ) ), OwnsKeys: true, Surface: TestSurfaceNames.ToolbarPopup ) );

        cases.Add( "sessions", new( s => s.Command( CommandNames.OpenSessionPanel ), OwnsKeys: true, Surface: TestSurfaceNames.Sessions ) );
        cases.Add( "boards", new( s => s.Command( CommandNames.ToggleSceneList ), OwnsKeys: true, Surface: TestSurfaceNames.Boards ) );
        cases.Add( "board-drag", new( s =>
        {
            s.Command( CommandNames.ToggleSceneList );
            s.App.SettleVisualTransitions( );
            var card = s
                .App.Build( )
                .First( node => node.Key.Owner == TestNodeNames.BoardsCard ).Bounds.Center;

            s
                .Press( card.X, card.Y )
                .Move( card.X + 35, card.Y + 25 );
        }, Refuse: true, OwnsKeys: true, Surface: TestSurfaceNames.Boards, Captured: true ) );

        cases.Add( "board-editor", new( s => s.Command( CommandNames.EditBoard ), OwnsKeys: true, Surface: TestSurfaceNames.BoardEditor ) );
        cases.Add( "prompt", new( s => s.Command( CommandNames.RenameScene ), Refuse: true, OwnsKeys: true, Surface: "rename" ) );
        cases.Add( "shortcut-capture", new( s => s
            .Command( CommandNames.OpenCommandPalette )
            .Text( "undo" )
            .Key( TestKeys.CtrlE ), Refuse: true, OwnsKeys: true, Surface: "shortcut-capture" ) );

        cases.Add( "color-picker", new( s => s.App.OpenColorPicker( ), Refuse: true, OwnsKeys: true, Surface: TestSurfaceNames.Picker ) );
        cases.Add( "eyedropper", new( s =>
        {
            s.App.OpenColorPicker( );
            s.App.BeginEyedropper( );
        }, Refuse: true, OwnsKeys: true, Surface: TestSurfaceNames.Eyedropper ) );

        cases.Add( "pen-feel", new( s =>
        {
            s.Command( CommandNames.EnterPenMode );
            var chip = Assert.Single( s.App.Build( ), node => node.Key.Owner == "toolbar:pen-feel" ).Bounds.Center;

            s
                .Press( chip.X, chip.Y )
                .Release( );
        }, Surface: "pen-feel" ) );
    }

    private static void AddOperations( Dictionary<string, ActiveCase> cases )
    {
        cases.Add( "measure", new( s => s.Command( CommandNames.ToggleMeasure ), Refuse: true, OwnsKeys: true, Surface: "measure" ) );
        cases.Add( "measure-drag", new( s => s
            .Command( CommandNames.ToggleMeasure )
            .Press( 700, 500 )
            .Move( 850, 650 ), Refuse: true, OwnsKeys: true, Surface: "measure", Captured: true ) );

        cases.Add( "region-picker", new( s => Region( s ), Refuse: true, OwnsKeys: true, Surface: TestSurfaceNames.RegionPicker ) );
        cases.Add( "region-drag", new( s => Region( s )
            .Press( 700, 500 )
            .Move( 850, 650 ), Refuse: true, OwnsKeys: true, Surface: TestSurfaceNames.RegionPicker, Captured: true ) );

        cases.Add( "review", new( s => Review( s ), Refuse: true, OwnsKeys: true, Surface: TestSurfaceNames.Review ) );
        cases.Add( "review-drag", new( s =>
        {
            Review( s );
            var image = Assert.Single( s.App.Build( ), node => node.Key.Owner == "review:image" ).Bounds;

            s
                .Press( image.Left + 10, image.Top + 10 )
                .Move( image.Left + 40, image.Top + 40 );
        }, Refuse: true, OwnsKeys: true, Surface: TestSurfaceNames.Review, Captured: true ) );

        cases.Add( "review-preparing", new( s => s.Command( CommandNames.ReviewCanvasPng ), Refuse: true, OwnsKeys: true, Surface: TestSurfaceNames.Review ) );
        cases.Add( "export", new( s => s.Command( CommandNames.SaveCanvasPng ), Refuse: true, Surface: "export" ) );
        cases.Add( "capture", new( s => s.Command( CommandNames.CaptureFullScreen ), Refuse: true, OwnsKeys: true, Surface: "capture" ) );
        cases.Add( "capture-delivery", new( s =>
        {
            s.Command( CommandNames.CaptureFullScreen );
            var request = Assert.Single( s.Effects.OfType<CaptureScreen>( ) );
            s.Send( new AcquisitionFinished( 0, request.Operation ) );
        }, Refuse: true, Surface: "capture" ) );

        cases.Add( "import", new( s => s.Command( CommandNames.ImportImageScene ), Refuse: true, OwnsKeys: true, Surface: "import" ) );
        cases.Add( "configurator", new( s => s.Command( CommandNames.OpenConfigurator ), Refuse: true, OwnsKeys: true, Surface: "configurator" ) );
        cases.Add( "about", new( s => s.Command( CommandNames.OpenAbout ), Refuse: true, OwnsKeys: true, Surface: "about" ) );
        cases.Add( "text-scan", new( s => Region( s, "copy_text_from_screen" )
            .Press( 700, 500 )
            .Move( 850, 650 )
            .Release( ), Surface: "text-scan" ) );

        cases.Add( "playback", new( s => s.Command( CommandNames.RedoAllDelayed ), OwnsKeys: true ) );
    }

    private static Scenario Region( Scenario s, string command = CommandNames.CaptureRegionInteractive )
    {
        s.App.DirectCapture = true;
        s.Command( command );
        var capture = s
            .Effects.OfType<CaptureBackground>( )
            .Last( );

        return s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( new( new string( 'e', 64 ) ), true ), new byte[] { 1 } ) );
    }

    private static Scenario Review( Scenario s )
    {
        s.Command( CommandNames.ReviewCanvasPng );
        var request = Assert.Single( s.Effects.OfType<StartReviewPreparation>( ) );

        return s.Complete( request, new ReviewImage( new byte[] { 1 }, new byte[] { 2 }, 400, 300, new DiagnosticWorkerNotice( "Matrix review" ) ) );
    }
}
