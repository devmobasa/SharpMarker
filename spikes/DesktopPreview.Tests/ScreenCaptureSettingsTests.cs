namespace SharpMarker.DesktopPreview.Tests;

public sealed class ScreenCaptureSettingsTests
{
    [Fact]
    public async Task SettingsActionOpensOnlyTheScreenRecordingPane( )
    {
        IReadOnlyList<string>? arguments = null;
        var launcher = new PreviewLauncher( ( args, _ ) =>
        {
            arguments = args;

            return Task.CompletedTask;
        } );
        await launcher.OpenAsync( CaptureNames.MacScreenRecordingSettings, PreviewOpenKind.ScreenCaptureSettings, CancellationToken.None );
        Assert.Equal( new[] { "x-apple.systempreferences:com.apple.preference.security?Privacy_ScreenCapture" }, arguments );
        await Assert.ThrowsAsync<ArgumentException>( ( ) =>
            launcher.OpenAsync( "x-apple.systempreferences:other", PreviewOpenKind.ScreenCaptureSettings, CancellationToken.None ) );
    }
}
