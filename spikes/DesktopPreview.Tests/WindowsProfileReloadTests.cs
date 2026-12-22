using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Interaction;
using SharpMarker.Interaction.Input;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class WindowsProfileReloadTests
{
    [Fact]
    [Trait( "Category", "Windows" )]
    public void LockedPaletteRecentsDeferProfileLoadUntilHistoryCanBeRead( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        var paths = AppPaths.ForProfile( directory.Root );
        var profile = new PreviewProfile( directory.Root );
        var recents = new PaletteRecents( [], [Guid.NewGuid( ).ToString( )] );
        profile.PreparePaletteRecents( recents )( );

        using ( var unavailable = new FileStream( paths.PaletteRecents, FileMode.Open, FileAccess.ReadWrite, FileShare.None ) )
        {
            Assert.Throws<WindowsProfileBusyException>( profile.Load );
        }

        Assert.Equal( recents.Pages, profile.Load( ).PaletteRecents.Pages.AsEnumerable( ) );
    }

    [Fact]
    [Trait( "Category", "Windows" )]
    public void UnreadablePaletteRecentsAllowProfileLoadAndProtectHistoryFromWrites( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        var paths = AppPaths.ForProfile( directory.Root );
        var profile = new PreviewProfile( directory.Root );
        var config = PreviewProfile.DefaultConfig;
        var changed = config with { Toolbar = config.Toolbar with { Scale = 1.25f } };
        profile.PrepareConfig( changed )( );
        Directory.CreateDirectory( paths.PaletteRecents );

        var preferences = profile.Load( );

        Assert.Equal( changed.Toolbar.Scale, preferences.Authored.Toolbar.Scale );
        Assert.Equal( PaletteRecents.Empty, preferences.PaletteRecents );
        Assert.Contains( preferences.Problems,
            problem => problem( UiText.English ).Contains( Path.GetFileName( paths.PaletteRecents ), StringComparison.Ordinal ) );

        // Clearing the obstruction alone must not let the loaded profile replace unread history.
        Directory.Delete( paths.PaletteRecents );
        var recents = new PaletteRecents( [], [Guid.NewGuid( ).ToString( )] );
        Assert.Throws<PreviewNoticeException>( profile.PreparePaletteRecents( recents ) );
        Assert.False( File.Exists( paths.PaletteRecents ) );
    }

    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task ReloadKeepsRepairedPaletteRecentsReadOnlyUntilRestart( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        var paths = AppPaths.ForProfile( directory.Root );
        var profile = new PreviewProfile( directory.Root );
        var backup = directory.File( "recents-backup.json" );
        Assert.True( new OnboardingStore( paths.Onboarding ).Save( OnboardingDocument.Seen ).Success );
        profile.PreparePaletteRecents( new( [CommandIds.ToolRectangle], [] ) )( );
        File.Move( paths.PaletteRecents, backup );
        Directory.CreateDirectory( paths.PaletteRecents );

        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        await panel.InitializeWindowsProfileAsync( );
        Assert.Empty( session.Preferences.PaletteRecents.Commands );

        Directory.Delete( paths.PaletteRecents );
        File.Move( backup, paths.PaletteRecents );
        await panel.ReloadProfileAsync( );
        Assert.Empty( session.Preferences.PaletteRecents.Commands );

        ChooseLineFromPalette( session );
        await panel.SettingsSaved;

        Assert.Equal( [CommandIds.ToolLine], session.Preferences.PaletteRecents.Commands.AsEnumerable( ) );
        var restarted = new PreviewProfile( directory.Root );
        Assert.Equal( [CommandIds.ToolRectangle], restarted.Load( ).PaletteRecents.Commands.AsEnumerable( ) );
    }

    [AvaloniaFact]
    public async Task SettingsReloadKeepsTheRecentCommandWhoseWriteWasLocked( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var paths = AppPaths.ForProfile( directory.Root );
        var store = new PaletteRecentsStore( paths );
        Assert.True( store.Save( new( [CommandIds.ToolRectangle], [] ) ).Success );
        Assert.True( new OnboardingStore( paths.Onboarding ).Save( OnboardingDocument.Seen ).Success );

        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        await panel.InitializeWindowsProfileAsync( );
        Assert.Equal( [CommandIds.ToolRectangle], session.Preferences.PaletteRecents.Commands.AsEnumerable( ) );

        using ( var locked = NativeFiles.TryLockOnce( paths.PaletteRecents + PathNames.Lock ) )
        {
            Assert.NotNull( locked );
            ChooseLineFromPalette( session );
            await panel.SettingsSaved;
        }

        Assert.Equal( [CommandIds.ToolLine, CommandIds.ToolRectangle], session.Preferences.PaletteRecents.Commands.AsEnumerable( ) );
        Assert.Equal( [CommandIds.ToolRectangle], store.Load( ).Commands.AsEnumerable( ) );

        var config = new ConfigurationStore( paths );
        var original = config.Load( );
        const float newScale = 1.25f;
        var changed = original.Config with { Toolbar = original.Config.Toolbar with { Scale = newScale } };
        Assert.True( config.Save( changed, original.Version ).Success );

        await panel.ReloadProfileAsync( );

        Assert.Equal( newScale, session.Controller.State.Config.Toolbar.Scale );
        Assert.Equal( [CommandIds.ToolLine, CommandIds.ToolRectangle], session.Preferences.PaletteRecents.Commands.AsEnumerable( ) );
        session.Execute( CommandNames.OpenCommandPalette );
        session.Controller.SettleVisualTransitions( );
        var line = session.Controller.Commands.Get( CommandNames.EnterLineMode ).Label;
        var recent = session.Controller.UiText.CommandPanel.Recent;
        var shown = RowLabels( session );
        var heading = shown.FindIndex( label => string.Equals( label, recent, StringComparison.OrdinalIgnoreCase ) );

        Assert.InRange( heading, 0, shown.Count - 2 );
        Assert.Equal( line, shown[heading + 1] );
    }

    /// <summary>The labels of the widgets drawn, in order, so a row can be found under its heading.</summary>
    private static List<string> RowLabels( PreviewSession session ) =>
        session.Controller
            .Build( )
            .Select( node => node.Payload )
            .OfType<WidgetVisual>( )
            .Select( visual => visual.Label )
            .ToList( );

    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task ACommittedEditorSaveSurvivesASharingViolationWhileTheCompanionIsOpen( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        var paths = AppPaths.ForProfile( directory.Root );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        await panel.InitializeWindowsProfileAsync( );
        var close = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var opened = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        session.CompanionRequested = async ( _, stop ) =>
        {
            opened.SetResult( );
            await close.Task.WaitAsync( stop );

            return OperationCompletion<OperationMessage>.Noted( WorkerNoticeId.SettingsClosed );
        };
        session.Execute( CommandNames.OpenConfigurator );
        await opened.Task.WaitAsync( TimeSpan.FromSeconds( 3 ) );

        try
        {
            var store = new ConfigurationStore( paths );
            var original = store.Load( );
            var changed = original.Config with { Toolbar = original.Config.Toolbar with { Scale = 1.25f } };
            Assert.True( store.Save( changed, original.Version ).Success );
            using ( var unavailable = new FileStream( paths.Config, FileMode.Open, FileAccess.ReadWrite, FileShare.None ) )
            {
                await Task.Delay( 1250 );
                Assert.NotEqual( changed.Toolbar.Scale, session.Controller.State.Config.Toolbar.Scale );
            }

            using var deadline = new CancellationTokenSource( TimeSpan.FromSeconds( 4 ) );
            while ( session.Controller.State.Config.Toolbar.Scale != changed.Toolbar.Scale )
            {
                await Task.Delay( 25, deadline.Token );
            }

            Assert.False( session.CompanionWork.IsCompleted );
            Assert.Equal( changed.Toolbar.Scale, new ConfigurationStore( paths ).Load( ).Config.Toolbar.Scale );
        }
        finally
        {
            close.TrySetResult( );
            await session.CompanionWork.WaitAsync( TimeSpan.FromSeconds( 3 ) );
        }
    }

    private static void ChooseLineFromPalette( PreviewSession session )
    {
        var line = session.Controller.Commands.Get( CommandNames.EnterLineMode );
        session.Execute( CommandNames.OpenCommandPalette );
        session.Handle( new TextCommit( session.Now, line.Label, 0, 0 ) );
        session.Handle( new KeyEvent( session.Now, KeyCode.Enter, "", true, false, Modifiers.None ) );
    }
}
