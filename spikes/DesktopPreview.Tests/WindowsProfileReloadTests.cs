using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class WindowsProfileReloadTests
{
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
}
