using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Interaction;
using MouseButton = SharpMarker.Interaction.Input.MouseButton;

namespace SharpMarker.Desktop.Tests;

/// <summary>Regressions from the review of the engine-passthrough coupling and the host's fixed settings.</summary>
public sealed class PassThroughModeTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public void HideThenShowResumesThePreviousModeWithOneHideTransition( bool drawing )
    {
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            if ( !drawing )
            {
                panel.PassThrough( );
                EditingTestHost.Pump( );
            }

            Assert.Equal( drawing, panel.IsDrawing );
            var before = session.Snapshot;
            var changes = 0;
            panel.StateChanged += ( ) => changes++;

            panel.HideOverlay( );
            Assert.Equal( 1, changes );
            Assert.False( panel.IsInkVisible );

            var show = panel
                .GetVisualDescendants( )
                .OfType<Button>( )
                .Single( button => button.Content as string == "Show" );
            show.RaiseEvent( new RoutedEventArgs( Button.ClickEvent ) );

            EditingTestHost.Pump( );
            Assert.True( panel.IsInkVisible );
            Assert.Equal( drawing, panel.IsDrawing );
            Assert.Equal( !drawing, session.Controller.PassingThrough );
            Assert.Same( before.Document, session.Snapshot.Document );
            Assert.Same( before.Histories, session.Snapshot.Histories );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public void ARefusedPassThroughOverABoardKeepsTheOverlayTakingInput( )
    {
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            session.Execute( CommandNames.ToggleWhiteboard );
            panel.PassThrough( );
            EditingTestHost.Pump( );
            Assert.False( session.Controller.Passthrough );
            Assert.True( panel.IsDrawing );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public void ShowAtStartOffStartsEachShowingWithTheToolbarHidden( )
    {
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            session.Controller.ConfigureToolbar( session.Controller.State.Toolbar with { ShowAtStart = false } );
            panel.HideOverlay( );
            panel.ToggleDrawing( );
            EditingTestHost.Pump( );
            Assert.False( session.Controller.State.Toolbar.Visible );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [Fact]
    public void ControlQHidesWhileTypingText( )
    {
        using var session = new PreviewSession( );
        var hides = 0;
        session.HideRequested += ( ) => hides++;
        session.Execute( CommandNames.EnterTextMode );
        session.Handle( new PointerButton( session.Now, new( 200, 300 ), MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, new( 200, 300 ), MouseButton.Left, false, Modifiers.None ) );
        Assert.True( session.Controller.Router.AcceptsText );

        var keys = new PreviewKeys( );
        var args = new KeyEventArgs { Key = Key.Q, KeySymbol = "q", KeyModifiers = KeyModifiers.Control };

        Assert.Equal( PreviewKeyRoute.Delivered, keys.RouteCanvas( session, args, pressed: true, canStart: true ) );
        Assert.Equal( 1, hides );
    }

    [Fact]
    public void ChangingAValueTheHostKeepsFixedIsPutBackAndExplainedAndKeepsTheToolbar( )
    {
        using var session = new PreviewSession( );
        PreviewSettingsChange? saved = null;
        session.SettingsChanged += change => saved = change;
        session.Execute( CommandNames.ToolbarLayoutAdvanced );
        var effective = session.Controller.State.Config;
        var saving = effective with { Daemon = effective.Daemon with { Enabled = true } };

        // The engine applies a setting before asking to save it, so the running engine holds the value the host keeps fixed.
        session.Controller.ApplyConfiguration( saving );
        session.Controller.ConfigureToolbar( session.Controller.State.Toolbar with { Layout = ToolbarLayout.Advanced } );
        Assert.True( session.Controller.State.Config.Daemon.Enabled );
        session.Apply( Outcome.With( new SaveConfiguration( saving ) ) );

        Assert.False( session.Controller.State.Config.Daemon.Enabled );
        Assert.Equal( ToolbarLayout.Advanced, session.Controller.State.Toolbar.Layout );
        Assert.Contains( $"not available in {PreviewBuild.BuildName}", session.Controller.State.Notices.Text, StringComparison.Ordinal );
        Assert.Equal( new AppConfig( ).Session.Save, Assert.IsType<PreviewConfigChange>( saved ).Authored.Session.Save );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void AnInvalidSettingsValueKeepsTheOtherFilesAndACopyOfTheDamagedOne( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        File.WriteAllText( directory.File( "config.json" ), """{"schemaVersion":2}""" );
        var toolbar = PreviewProfile.DefaultConfig.Toolbar with { Layout = ToolbarLayout.Advanced };
        var profile = new PreviewProfile( directory.Root );
        profile.PrepareToolbar( toolbar )( );

        var loaded = new PreviewProfile( directory.Root ).Load( );

        Assert.Contains( loaded.Problems, problem => problem( UiText.English ).StartsWith( "config.json", StringComparison.Ordinal ) );
        Assert.Equal( ToolbarLayout.Advanced, loaded.Toolbar.Layout );
        Assert.True( File.Exists( directory.File( "config.json.damaged" ) ) );
    }

    [AvaloniaFact]
    public void DrawingWhilePassingThroughTakesInputAndPassThroughStopsIt( )
    {
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            panel.PassThrough( );
            EditingTestHost.Pump( );
            session.Execute( CommandNames.PassthroughDrawToggle );
            EditingTestHost.Pump( );
            Assert.True( session.Controller.Passthrough );
            Assert.True( panel.IsDrawing );

            panel.PassThrough( );

            EditingTestHost.Pump( );
            Assert.False( panel.IsDrawing );
            Assert.True( session.Controller.PassingThrough );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void AnUnreadableFileThatCannotBeCopiedAsideIsNeverReplaced( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        File.WriteAllText( directory.File( "config.json" ), "{broken" );
        Directory.CreateDirectory( directory.File( "config.json.damaged" ) );
        var profile = new PreviewProfile( directory.Root );

        var loaded = profile.Load( );

        Assert.Contains( loaded.Problems, problem => problem( UiText.English ).Contains( "kept unchanged", StringComparison.Ordinal ) );
        Assert.Throws<PreviewNoticeException>( profile.PrepareConfig( loaded.Authored ) );
        Assert.Equal( "{broken", File.ReadAllText( directory.File( "config.json" ) ) );
    }

    [Fact]
    public void TurningRememberOffInTheToolbarStopsRestoringItsChoices( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var toolbar = PreviewProfile.DefaultConfig.Toolbar with { Layout = ToolbarLayout.Advanced, RememberState = false };
        new PreviewProfile( directory.Root ).PrepareToolbar( toolbar )( );

        var loaded = new PreviewProfile( directory.Root ).Load( );

        Assert.Equal( PreviewProfile.DefaultConfig.Toolbar.Layout, loaded.Toolbar.Layout );
        Assert.False( loaded.Toolbar.RememberState );
    }

    [AvaloniaFact]
    public async Task ReopenedBoardInkStaysHiddenUntilDraw( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var original = new PreviewSession( );
        original.AddTestScene( );
        original.Execute( CommandNames.ToggleWhiteboard );
        var defaultPath = AppPaths.ForProfile( directory.Root ).DefaultSession;
        using ( var store = new SharpMarker.Services.Persistence.SessionStore( defaultPath ) )
        {
            var saved = store.Save( original.Snapshot, 0 );
            Assert.True( saved.Success );
            saved.Value!.Dispose( );
        }

        var restored = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, restored, settingsPath: directory.File( "settings.json" ) );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            await panel.InitializeRecoveryAsync( );
            Assert.False( restored.HasChanges );
            Assert.False( panel.IsInkVisible );
            Assert.False( panel.IsDrawing );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
            panel.Dispose( );
            panel.Close( );
        }
    }
}
