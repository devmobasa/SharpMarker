using Avalonia.Headless.XUnit;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>A failure whose cause the user is not shown leaves its name and the error's type in the host's log, and never its message.</summary>
public sealed class FailureReportTests
{
    private const string PrivateText = "/home/someone/Secret plan.png could not be read";

    [AvaloniaFact]
    public async Task AFailedWorkerLeavesOneLogEntryWithItsOperationAndErrorType( )
    {
        var recorded = new List<string>( );
        using var session = new PreviewSession( );
        session.Links.Failures.SendTo( ( name, error ) => recorded.Add( $"{name} {error?.GetType( ).Name}" ) );
        var admission = session.Controller.State.Operations.Admit( OperationSlot.Capture, UiText.English.Operations );

        await session.RunOperation( new CaptureScreen( admission.Id, "region", "clipboard" ),
            _ => Task.FromException<OperationCompletion>( new InvalidOperationException( PrivateText ) ) );

        Assert.Equal( ["preview.CaptureScreen InvalidOperationException"], recorded );
        Assert.Contains( "Recent failures: preview.CaptureScreen: InvalidOperationException", session.DescribeDebugInfo( ), StringComparison.Ordinal );
        Assert.DoesNotContain( "Secret plan", session.DescribeDebugInfo( ), StringComparison.Ordinal );
    }

    [AvaloniaFact]
    public async Task ThePanelReportsSettingsItCannotReadToTheHostLog( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var recorded = new List<string>( );
        using var session = new PreviewSession( );
        session.Links.Failures.SendTo( ( name, _ ) => recorded.Add( name ) );
        File.WriteAllText( directory.File( "ui.json" ), "{broken" );
        var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ), windowedSample: false );

        try
        {
            await panel.InitializeRecoveryAsync( );

            Assert.Contains( "preview.settings", recorded );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
            panel.Dispose( );
            await panel.SettingsSaved;
            panel.Close( );
        }
    }

    [Fact]
    public void WithoutAHostLogStandardErrorGetsTheNameAndTypeOnly( )
    {
        using var console = new StringWriter( );
        var failures = new PreviewFailures( console );

        failures.Report( PreviewFailureNames.ClipboardImage, new IOException( PrivateText ) );

        Assert.Equal( $"preview.clipboard-image: IOException{Environment.NewLine}", console.ToString( ) );
    }

    [Fact]
    public void OnlyTheLastFiveFailuresStayForTheDebugInformation( )
    {
        using var console = new StringWriter( );
        var failures = new PreviewFailures( console );
        Assert.Equal( "none", failures.DescribeRecent( ) );

        for ( var index = 1; index <= 7; index++ )
        {
            failures.Report( $"preview.test-{index}" );
        }

        Assert.Equal( "preview.test-3, preview.test-4, preview.test-5, preview.test-6, preview.test-7", failures.DescribeRecent( ) );
    }
}
