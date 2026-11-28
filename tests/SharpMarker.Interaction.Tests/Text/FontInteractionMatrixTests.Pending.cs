using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class FontInteractionMatrixTests
{
    private static void AddPendingInteractions( Dictionary<string, ActiveCase> cases )
    {
        cases.Add( "group-move", new( s => s
            .Press( 200, 405 )
            .Move( 250, 450 ), Refuse: true, Captured: true ) );

        cases.Add( "group-resize", new( s => DragHandle( s, "selection:se" ), Refuse: true, Captured: true ) );
        cases.Add( "group-rotation", new( s => DragHandle( s, "selection:rotate" ), Refuse: true, Captured: true ) );
        cases.Add( "text-wrap", new( s => DragHandle( s, "selection:e" ), Refuse: true, Captured: true ) );
        cases.Add( "typed-wrap", new( s => DragHandle( Draft( s ), "text-wrap" ), Refuse: true, Text: true, Captured: true ) );
        cases.Add( "typed-preview", new( s => Draft( s ), Refuse: true, Text: true, Edit: s => Preview( s, "fontSize", 40 ) ) );
        cases.Add( "toolbar-slider", new( s => DragSlider( s, "toolbar:font" ), Refuse: true, Captured: true ) );
        cases.Add( "properties-slider", new( s =>
        {
            s.Command( CommandNames.OpenSelectionProperties );
            DragSlider( s, "properties:fontSize" );
        }, Refuse: true, Surface: TestSurfaceNames.Properties, Captured: true ) );

        cases.Add( "slider-entry", new( s => SliderEntry( s ), Refuse: true, OwnsKeys: true ) );
        cases.Add( "typed-slider-entry", new( s => SliderEntry( Draft( s ) ), Refuse: true, Text: true, OwnsKeys: true ) );
        cases.Add( "toolbar-drag", new( s => DragHandle( s, TestNodeNames.ToolbarGrip ), Refuse: true, Captured: true ) );
        cases.Add( "font-row-press", new( s =>
        {
            s
                .Command( CommandNames.OpenFontPicker )
                .Text( "Monospace" );

            var row = Assert.Single( s.App.Build( ), node => node.Key.Owner == "fonts:row" ).Bounds.Center;

            s.Press( row.X, row.Y );
        }, Refuse: true, OwnsKeys: true, Surface: "fonts", Captured: true ) );

        cases.Add( "palette-row-press", new( s =>
        {
            s
                .Command( CommandNames.OpenCommandPalette )
                .Text( "next font family" );

            var row = s
                .App.Build( )
                .First( node => node.Key.Owner == TestNodeNames.PaletteRow ).Bounds.Center;

            s.Press( row.X, row.Y );
        }, Refuse: true, OwnsKeys: true, Surface: TestSurfaceNames.Palette, Captured: true ) );

        cases.Add( "menu-row-press", new( s =>
        {
            s
                .Press( 1000, 700, button: MouseButton.Right )
                .Release( button: MouseButton.Right );

            var row = s
                .App.Build( )
                .First( node => node.Key.Owner == TestNodeNames.MenuRow ).Bounds.Center;

            s.Press( row.X, row.Y );
        }, Refuse: true, OwnsKeys: true, Surface: TestSurfaceNames.Menu, Captured: true ) );

        cases.Add( "radial-size", new( s =>
        {
            s
                .Move( 600, 400 )
                .Command( CommandNames.ToggleRadialMenu )
                .Press( 600, 216 )
                .Move( 650, 230 );
        }, Refuse: true, Surface: TestSurfaceNames.RadialMenu, Captured: true ) );

        cases.Add( "color-drag", new( s =>
        {
            s.App.OpenColorPicker( );
            var panel = Assert.Single( s.App.Build( ), node => node.Key.Owner == "picker" ).Bounds;

            s
                .Press( panel.Left + 50, panel.Top + 60 )
                .Move( panel.Left + 70, panel.Top + 80 );
        }, Refuse: true, OwnsKeys: true, Surface: TestSurfaceNames.Picker, Captured: true ) );

        cases.Add( "region-freezing", new( s =>
        {
            s.App.DirectCapture = true;
            s.Command( CommandNames.CaptureRegionInteractive );
            Assert.NotEmpty( s.Effects.OfType<CaptureBackground>( ) );
        }, Refuse: true, OwnsKeys: true, Surface: TestSurfaceNames.RegionPicker ) );

        cases.Add( "pending-paste", new( s =>
        {
            s.Command( CommandNames.PasteShapes );
            Assert.NotEmpty( s.Effects.OfType<ReadPaste>( ) );
        } ) );

        cases.Add( "pending-redaction", new( s =>
        {
            s
                .Command( CommandNames.EnterRedactionMode )
                .Command( CommandNames.RedactionBlur )
                .Press( 700, 500 )
                .Move( 850, 650 )
                .Release( );

            Assert.NotEmpty( s.Effects.OfType<CaptureBackground>( ) );
        }, RestoredPresetFamily: "Monospace" ) );

        cases.Add( "text-paste", new( s => Draft( s )
            .Key( TestKeys.CtrlV ), Text: true ) );

        cases.Add( "tour", new( s => s.Command( CommandNames.ReplayTour ), Surface: "tour" ) );
        cases.Add( "spotlight", new( s => s
            .Command( CommandNames.ToggleSpotlight )
            .Move( 700, 500 ) ) );

        cases.Add( "view-settling", new( s =>
        {
            s.Command( CommandNames.ZoomIn );
            Assert.True( s.App.IsViewGestureActive );
        } ) );

        cases.Add( "image-chooser", new( s => s.Command( CommandNames.InsertImageObject ), Refuse: true, OwnsKeys: true, Surface: "shape-clipboard" ) );
        cases.Add( "session-chooser", new( s =>
        {
            s.App.ConfigureSessions( new( "Matrix", FileOperationsAvailable: true ) );
            s
                .Command( CommandNames.OpenSessionPanel )
                .Key( TestKeys.ArrowDown )
                .Key( TestKeys.Enter );

            Assert.NotEmpty( s.Effects.OfType<SessionFileRequest>( ) );
        }, Refuse: true, OwnsKeys: true, Surface: "session-file" ) );
    }

    private static void DragSlider( Scenario s, string owner )
    {
        var node = Assert.Single( s.App.Build( ), node => node.Key.Owner == owner );
        var visual = Assert.IsType<WidgetVisual>( node.Payload ).Slider!;

        var track = Slider.Track( node.Bounds, visual.Inline );
        var x = track.Left + visual.Fraction * track.Width;
        s
            .Press( x, track.Top )
            .Move( x + 25, track.Top );
    }

    private static void SliderEntry( Scenario s )
    {
        var node = Assert.Single( s.App.Build( ), node => node.Key.Owner == "toolbar:font" );
        s
            .Press( node.Bounds.Right - 8, node.Bounds.Center.Y )
            .Release( )
            .Text( "40" );

        Assert.NotNull( s.App.Router.TextInput );
    }
}
