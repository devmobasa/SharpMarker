using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class AboutCommandTests
{
    [Fact]
    public void AboutIsAMenuAndPaletteCommandWithoutADefaultKey( )
    {
        var catalog = new CommandCatalog( new AppConfig( ), UiText.English.Commands, UiText.English.Drag );
        var about = catalog.Get( CommandNames.OpenAbout );

        Assert.Equal( "app.open-about", about.Id.Value );
        Assert.Equal( "About Wayscriber…", about.Label );
        Assert.Empty( about.Specification.DefaultBindings );
        Assert.Empty( catalog.Bindings( about.Id ) );
        Assert.Equal( CommandVisibility.Menu | CommandVisibility.Palette, about.Specification.Exposure );
        Assert.DoesNotContain( about, catalog.Help( ) );
    }

    [Theory]
    [InlineData( "about" )]
    [InlineData( "version" )]
    [InlineData( "commit" )]
    public void ThePaletteFindsAboutByItsWords( string query )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.OpenCommandPalette )
            .Text( query );

        var rows = s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )
            .Select( node => (( WidgetVisual ) node.Payload).Label )
            .ToArray( );

        Assert.Contains( "About Wayscriber…", rows );
        Assert.Contains( new CommandCatalog( new AppConfig( ), UiText.English.Commands,
             UiText.English.Drag ).Get( CommandNames.OpenAbout ), new CommandCatalog( new AppConfig( ), UiText.English.Commands,
                  UiText.English.Drag ).Search( query ) );
    }

    [Fact]
    public void TheMenuRowAndThePaletteRunTheSameCommandAndNeitherExitsTheOverlay( )
    {
        var menu = Scenario
            .Start( size: new( 800, 1000 ) )
            .Press( 300, 200, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        var row = menu
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual { Label: "About Wayscriber…" } );

        menu
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( );

        var palette = Scenario
            .Start( )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "about" )
            .Key( TestKeys.Enter );

        foreach ( var s in new[] { menu, palette } )
        {
            Assert.Single( s.Effects.OfType<LaunchAbout>( ) );
            Assert.Empty( s.Effects.OfType<Exit>( ) );
            Assert.Empty( s.Effects.OfType<LaunchConfigurator>( ) );
            Assert.True( s.App.State.Operations.IsBusy( OperationSlot.About ) );
            Assert.Equal( "about", s.Surfaces[^1] );
            Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );
            Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        }
    }

    [Fact]
    public void TheOpeningStateNamesAboutAndOffersCancel( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.OpenAbout );

        var labels = s
            .App.Build( )
            .Where( node => node.Key.Owner == "about" )
            .Select( node => (( WidgetVisual ) node.Payload).Label )
            .ToArray( );

        Assert.Contains( "Opening About…", labels );
        Assert.Contains( "Cancel", labels );
    }

    [Fact]
    public void ASecondRequestWhileAboutIsOpeningIsRefusedWithoutASecondLaunch( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.OpenAbout )
            .Command( CommandNames.OpenAbout )
            .Command( CommandNames.OpenConfigurator );

        Assert.Single( s.Effects.OfType<LaunchAbout>( ) );
        Assert.Empty( s.Effects.OfType<LaunchConfigurator>( ) );
        Assert.Equal( "Finish the current operation first", s.App.State.Notices.Text );
    }

    [Fact]
    public void AboutIsRefusedWhileSettingsAreOpen( )
    {
        var s = Scenario
            .Start( )
            .Key( TestKeys.F11 )
            .Command( CommandNames.OpenAbout );

        Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) );
        Assert.Empty( s.Effects.OfType<LaunchAbout>( ) );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.About ) );
    }

    [Fact]
    public void AboutIsRefusedDuringAHeldGestureAndTheStrokeIsUnaffected( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterPenMode )
            .Press( 100, 100 )
            .Move( 140, 120 )
            .Command( CommandNames.OpenAbout );

        Assert.Empty( s.Effects.OfType<LaunchAbout>( ) );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.About ) );
        Assert.Equal( "Finish the current operation first", s.App.State.Notices.Text );

        s
            .Move( 180, 140 )
            .Release( );

        Assert.IsType<StrokeShape>( Assert.Single( s.Scene.Shapes ) );
    }

    [Fact]
    public void AboutKeepsTheTextBeingTypedAsAShape( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 220, 220 )
            .Release( )
            .Text( "keep me" )
            .Command( CommandNames.OpenAbout );

        Assert.Equal( "keep me", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );

        Assert.Single( s.Effects.OfType<LaunchAbout>( ) );
        Assert.Equal( 1, s.UndoCount );
    }

    [Fact]
    public void EscapeCancelsOpeningAndTheCompletionReleasesTheSlot( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.OpenAbout );

        var launch = Assert.Single( s.Effects.OfType<LaunchAbout>( ) );

        s.Key( TestKeys.Escape );
        var cancel = Assert.Single( s.Effects.OfType<CancelOperation>( ) );
        Assert.Equal( launch.Operation, cancel.Operation );
        Assert.Empty( s.Effects.OfType<Exit>( ) );

        s.Complete( launch, new OperationFailure( "About canceled" ) );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.About ) );
        Assert.DoesNotContain( "about", s.Surfaces );
        Assert.Empty( s.Effects.OfType<Exit>( ) );

        s.Command( CommandNames.OpenAbout );
        Assert.Equal( 2, s
            .Effects.OfType<LaunchAbout>( )
            .Count( ) );
    }

    [Fact]
    public void ClosingAboutReturnsToTheSameDrawingWithItsNotice( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterPenMode )
            .Press( 100, 100 )
            .Move( 160, 130 )
            .Release( )
            .Command( CommandNames.OpenAbout );

        var launch = Assert.Single( s.Effects.OfType<LaunchAbout>( ) );

        s.Complete( launch, new OperationMessage( "About closed" ) );

        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.About ) );
        Assert.DoesNotContain( "about", s.Surfaces );
        Assert.Equal( "About closed", s.App.State.Notices.Text );
        Assert.Single( s.Scene.Shapes );
        Assert.Empty( s.Effects.OfType<Exit>( ) );
    }

    [Fact]
    public void AVisibleFailureIsShownWhenTheWindowCannotOpen( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.OpenAbout );

        var launch = Assert.Single( s.Effects.OfType<LaunchAbout>( ) );

        s.Complete( launch, new OperationFailure( "About companion is missing from this application bundle" ) );

        Assert.Equal( "About companion is missing from this application bundle", s.App.State.Notices.Text );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.About ) );
    }

    [Fact]
    public void ALateCompletionAfterHideChangesNothing( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.OpenAbout );

        var launch = Assert.Single( s.Effects.OfType<LaunchAbout>( ) );

        var suspended = s.App.Suspend( );
        Assert.Contains( suspended.Effects.OfType<CancelOperation>( ), cancel => cancel.Operation == launch.Operation );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.About ) );

        s
            .Command( CommandNames.EnterHighlighterMode )
            .Complete( launch, new OperationMessage( "About closed" ) );

        Assert.NotEqual( "About closed", s.App.State.Notices.Text );
        Assert.DoesNotContain( "about", s.Surfaces );
        Assert.Equal( Tool.Highlighter, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void TheToolbarMoreMenuOpensAboutBesideHelpAndClosesItself( )
    {
        var s = Scenario.Start( size: new( 1280, 900 ) );
        s.App.OpenToolbarMenu( "overflow", new( 0, 0, 32, 32 ) );
        var labels = s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "toolbar-popup:", StringComparison.Ordinal ) &&
                            node.Payload is WidgetVisual { Kind: WidgetKind.Toggle } )
            .Select( node => (( WidgetVisual ) node.Payload).Label )
            .ToList( );

        Assert.Equal( labels.IndexOf( "Help" ) + 1, labels.IndexOf( "About Wayscriber…" ) );

        var row = s
            .App.Build( )
            .Single( node => node.Key.Owner.StartsWith( "toolbar-popup:", StringComparison.Ordinal ) &&
                             node.Payload is WidgetVisual { Label: "About Wayscriber…" } );

        s
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( );

        Assert.Single( s.Effects.OfType<LaunchAbout>( ) );
        Assert.Empty( s.Effects.OfType<Exit>( ) );
        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, s.Surfaces );
        Assert.Equal( "about", s.Surfaces[^1] );
    }

    [Fact]
    public void EveryAppCatalogueCommandHasAnExplicitHandler( )
    {
        var names = CommandSpecifications
            .All.Where( specification => specification.Category == "App" )
            .Select( specification => specification.Name )
            .ToArray( );

        Assert.NotEmpty( names );
        foreach ( var name in names )
        {
            // The app reads the tour's saved state as it starts; Replay the tour saves where the tour stands once it has.
            // Open log folder needs the folder that a host writing logs supplies, and is hidden from the palette without one.
            var s = Scenario.Start( );
            s.App.ConfigureOutputs( "DP-1", 2 );
            s.App.ConfigureOnboarding( new( ) { Tour = TourProgress.Completed, TipsAcknowledged = true } );
            s.App.ConfigureLogFolder( Path.Combine( "profile", "logs" ) );
            s.Command( name );

            Assert.NotEqual( "This command is not available in the overlay", s.App.State.Notices.Text );
            if ( name == CommandNames.ShowActivity )
            {
                Assert.Contains( "activity", s.Surfaces );
            }
            else if ( s.Surfaces.Contains( TestSurfaceNames.Palette ) )
            {
                Assert.Contains( s.App.Build( ), node => node.Key.Owner == "palette:chip" );
            }
            else
            {
                Assert.NotEmpty( s.Effects );
            }
        }
    }
}
