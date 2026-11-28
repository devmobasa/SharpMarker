using System.Globalization;
using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>
/// A show refused because an operation holds the overlay, such as an export a hide kept, says why in a desktop notification: no overlay
/// shows the notice it used to be told in.
/// </summary>
[Collection( "Native overlay" )]
public sealed class ShowingBusyRefusalTests
{
    // Eight serialized sends, each within the 30-second helper budget of TestDesktopTools; a passing run returns as soon as they land.
    private const int AllCallsSeconds = 240;

    [Theory]
    [InlineData( "en", "Finish the current operation first: Image export", 0 )]
    [InlineData( "zh-CN", "请先完成当前操作：导出图像", 0 )]
    [InlineData( "en", "Finish the current operation first: Image export", 1.5 )]
    [SupportedOSPlatform( "linux" )]
    public async Task AShowRefusedWhileHiddenSaysWhyInADesktopNotification( string language, string expected, double firstSendDelaySeconds )
    {
        var delay = firstSendDelaySeconds.ToString( CultureInfo.InvariantCulture );

        await using var recorded = new RecordedTool( 8,
            "if [ ! -e \"$0.calls\" ]; then sleep " + delay + "; fi\n" +
            "printf '%s\\n' \"$*\" >> \"$0.calls\"\nprintf '73\\n'\n" );

        var notifier = recorded.Tool;
        using var daemon = new DaemonControlTests.Daemon( language: language,
            tools: TestDesktopTools.Create( ) with { Notifier = notifier.Path } );
        daemon.Controller.State.Operations.Admit( OperationSlot.Export, daemon.Controller.UiText.Operations );

        daemon.Handle( new ShowRequested( ) );
        daemon.ApplyLifecycleWithoutCompositor( );

        Assert.Null( daemon.Overlay );
        Assert.True( SpinWait.SpinUntil( ( ) => notifier.Calls( ).Length > 0, TimeSpan.FromSeconds( AllCallsSeconds ) ) );
        for ( var press = 0; press < 7; press++ )
        {
            daemon.Handle( new ShowRequested( ) );
            daemon.ApplyLifecycleWithoutCompositor( );
        }

        Assert.True( SpinWait.SpinUntil( ( ) => notifier.Calls( ).Length == 8, TimeSpan.FromSeconds( AllCallsSeconds ) ) );
        var calls = notifier.Calls( );
        Assert.Contains( expected, calls[0], StringComparison.Ordinal );
        Assert.Contains( "--print-id", calls[0], StringComparison.Ordinal );
        Assert.All( calls.Skip( 1 ), call => Assert.Contains( "--replace-id=73", call, StringComparison.Ordinal ) );
    }
}
