using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class InterfaceLanguageLifecycleTests
{
    [Theory]
    [InlineData( CommandNames.EditBoard, TestSurfaceNames.BoardEditor )]
    [InlineData( CommandNames.ToggleSceneList, TestSurfaceNames.Boards )]
    [InlineData( CommandNames.OpenSelectionProperties, TestSurfaceNames.Properties )]
    [InlineData( CommandNames.PeekBoards, TestSurfaceNames.Peek )]
    [InlineData( CommandNames.OpenSessionPanel, TestSurfaceNames.Sessions )]
    [InlineData( CommandNames.ToggleMeasure, "measure" )]
    [InlineData( CommandNames.RenameScene, "rename" )]
    public void CapturedPanelsCloseAndReopenWithTheNewText( string command, string id )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        if ( command == CommandNames.OpenSelectionProperties )
        {
            s.Press( 400, 500 ).Move( 500, 550 ).Release( ).Command( CommandNames.EnterSelectMode ).Command( CommandNames.SelectAllObjects );
        }

        s.Command( command );
        Assert.Contains( id, s.Surfaces );
        var old = s.App.State.Surfaces.Items.Single( surface => surface.Id.Value == id );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        Assert.DoesNotContain( old, s.App.State.Surfaces.Items );
        Assert.Null( s.App.Router.Captured );
        s.Command( command );
        Assert.Contains( id, s.Surfaces );
        var labels = s.App.Build( ).Where( node => node.Key.Owner.StartsWith( id, StringComparison.Ordinal ) )
            .Select( node => node.Payload ).Select( SurfaceLabel ).Append( s.App.State.Notices.Text ?? "" );
        Assert.Contains( labels, label => label.Contains( "[!!", StringComparison.Ordinal ) );
    }

    [Fact]
    public void CurrentTourCardAndGoalsSurviveAndItsTextRebuilds( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        s.App.ConfigureOnboarding( new( ) { Step = 1, Goals = ["Draw", "Undo", "Color"] } );
        var before = Card( s );
        Assert.Equal( "Colour and size", before.Title );
        Assert.Equal( [true, false], before.Tasks.Select( task => task.Done ) );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        var after = Card( s );
        Assert.Equal( before.Tasks.Select( task => task.Done ), after.Tasks.Select( task => task.Done ) );
        Assert.Equal( "[!! Colour ånd sizë !!]", after.Title );
        Assert.All( after.Tasks, task => Assert.Contains( "[!!", task.Label, StringComparison.Ordinal ) );
        Assert.StartsWith( "[!!", after.SkipLabel, StringComparison.Ordinal );
        Assert.StartsWith( "[!!", after.NextLabel, StringComparison.Ordinal );
        Assert.StartsWith( "[!!", after.Eyebrow, StringComparison.Ordinal );
    }

    [Fact]
    public void ExistingNoticeAndSavedToastKeepTheirTextAndActions( )
    {
        var s = Scenario.Start( ).Command( CommandNames.SaveCanvasPng );
        s.Complete( Assert.Single( s.Effects.OfType<ExportCanvas>( ) ), new OperationMessage( "Saved sample.png", SavedPath: "/sample.png" ) );
        s.App.Tell( "Completed before the switch" );
        var before = ToastLabels( s );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        Assert.Equal( "Completed before the switch", s.App.State.Notices.Text );
        Assert.Equal( before, ToastLabels( s ) );
        Assert.Contains( "Copy path", before );
        Assert.Contains( "Open folder", before );
    }

    [Fact]
    public void AWorkerResultFormatsOnTheOwnerAfterTheSwitch( )
    {
        var s = Scenario.Start( ).Command( CommandNames.ImportImageScene );
        var request = Assert.Single( s.Effects.OfType<OpenFileDialog>( ) );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        var asset = new AssetInfo( new( new string( 'a', 64 ) ), "image/png", 1, 1, 1 );
        s.Complete( request, new ImportedImage( asset, new byte[] { 1 }, "Sample" ) );
        Assert.Equal( "Sample", s.Scene.Name );
        Assert.Equal( "[!! Importëd Sample !!]", s.App.State.Notices.Text );
    }

    [Fact]
    public void HudRetainsItsInputsWhileMouseWordsRebuildAndKeycapsStayVerbatim( )
    {
        var s = Scenario.Start( new AppConfig { InputHud = new( ) { Enabled = true, ShowMouse = true } }, size: new( 1280, 800 ) )
            .Press( 300, 500 ).Release( );
        Assert.Contains( Chips( s ), label => label == "Left click" );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        Assert.Contains( Chips( s ), label => label == "[!! Lëft click !!]" );
        s.Key( TestKeys.CtrlZ );
        Assert.Contains( "Ctrl+Z", Chips( s ) );
    }

    private static string SurfaceLabel( object payload ) => payload switch
    {
        WidgetVisual widget => widget.Label,
        ScreenRegionVisual region => region.Legend ?? "",
        _ => ""
    };

    private static TourCardVisual Card( Scenario s ) => s.App.Build( ).Select( node => node.Payload ).OfType<TourCardVisual>( ).Single( );

    private static string[] ToastLabels( Scenario s ) => s.App.Build( ).Where( node => node.Key.Owner.StartsWith( "saved", StringComparison.Ordinal ) )
        .Select( node => node.Payload ).OfType<WidgetVisual>( ).Select( widget => widget.Label ).ToArray( );

    private static string[] Chips( Scenario s ) => s.App.Build( ).Where( node => node.Key.Owner.StartsWith( "input-hud:", StringComparison.Ordinal ) )
        .Select( node => node.Payload ).OfType<ChipVisual>( ).Select( chip => chip.Label ).ToArray( );
}
