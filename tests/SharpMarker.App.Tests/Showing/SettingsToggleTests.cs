using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Services.Images;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>
/// The show or hide toggle while the overlay's own Settings window is open: hiding would close the window with whatever is unsaved in it, so
/// the toggle is refused with the notice a tray-opened Settings already gives.
/// </summary>
[Collection( "Native overlay" )]
[SupportedOSPlatform( "linux" )]
public sealed class SettingsToggleTests
{
    private const int NotificationSeconds = 60;

    [Theory]
    [InlineData( "en", "Finish the current operation first: Settings" )]
    [InlineData( "zh-CN", "请先完成当前操作：设置" )]
    public async Task AToggleIsRefusedUntilSettingsCloses( string language, string expected )
    {
        using var companion = new StandInTool( "exit 0\n", "wayscriber-configurator" );
        await using var notifier = new RecordedTool( 1, "printf '%s\\n' \"$*\" >> \"$0.calls\"\nprintf '73\\n'\n" );
        var opened = new TaskCompletionSource<CancellationToken>( TaskCreationOptions.RunContinuationsAsynchronously );
        var closed = new TaskCompletionSource<CompanionResult>( TaskCreationOptions.RunContinuationsAsynchronously );
        using var daemon = new DaemonControlTests.Daemon( language: language, companionDirectory: companion.Folder,
            tools: TestDesktopTools.Create( ) with { Notifier = notifier.Tool.Path }, launcher: ( _, stop ) =>
            {
                opened.TrySetResult( stop );

                return closed.Task.WaitAsync( stop );
            } );

        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.Run( daemon.Controller.Execute( CommandNames.OpenConfigurator ) );
        daemon.PumpUntil( ( ) => opened.Task.IsCompleted );
        var ownerStop = await opened.Task;
        var overlay = daemon.Overlay;

        var timestamp = TimeProvider.System.GetTimestamp( );
        daemon.Handle( new ToggleRequested( timestamp ) );
        daemon.ApplyLifecycle( );

        Assert.Same( overlay, daemon.Overlay );
        Assert.False( ownerStop.IsCancellationRequested );
        Assert.True( daemon.Controller.State.Operations.IsBusy( OperationSlot.Configurator ) );
        Assert.Equal( expected, daemon.Controller.State.Notices.Text );
        Assert.True( SpinWait.SpinUntil( ( ) => notifier.Tool.Calls( ).Length == 1, TimeSpan.FromSeconds( NotificationSeconds ) ) );
        Assert.Contains( expected, notifier.Tool.Calls( )[0], StringComparison.Ordinal );

        closed.SetResult( new( null ) );
        daemon.PumpUntil( ( ) => !daemon.Controller.State.Operations.IsBusy( OperationSlot.Configurator ) );
        daemon.Handle( new ToggleRequested( timestamp + TimeProvider.System.TimestampFrequency ) );
        daemon.ApplyLifecycle( );

        Assert.Null( daemon.Overlay );
    }
}
