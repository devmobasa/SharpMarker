using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator.Tests;

/// <summary>Settings › System › Diagnostics against a fixed report: loading, cards, copying, refreshing and failures.</summary>
public sealed class DiagnosticsPageTests
{
    [AvaloniaFact]
    public async Task ThePageShowsLoadingUntilTheReportArrivesThenOneCardPerSection( )
    {
        var pending = new TaskCompletionSource<DoctorReport?>( TaskCreationOptions.RunContinuationsAsynchronously );
        var window = Show( new DiagnosticsPage( ConfiguratorText.English, _ => pending.Task ) );
        try
        {
            Assert.Equal( "Collecting diagnostics…", Status( window ) );
            Assert.False( Button( window, DiagnosticsNames.CopyDebugInfo ).IsEnabled );

            pending.SetResult( DiagnosticsSamples.Report( ) );
            await Until( ( ) => Status( window ) == "Generated 2026-10-29 09:30:15 UTC" );

            Assert.Equal( Enum.GetValues<DoctorSectionId>( ).Length, AboutWindowTests.Find<StackPanel>( window, DiagnosticsNames.Sections ).Children.Count );
            Assert.Equal( ["v6", "v5", "missing"], Enumerable.Range( 0, 3 ).Select( row => Value( window, DoctorSectionId.Wayland, row ) ) );
            Assert.Equal( "~/.config/wayscriber/config.json", Value( window, DoctorSectionId.Files, 0 ) );
            Assert.Equal( ["F1", "Ctrl+Shift+X"], Enumerable.Range( 0, 2 ).Select( row => Value( window, DoctorSectionId.HyprlandKeys, row ) ) );
            Assert.True( Button( window, DiagnosticsNames.CopyDebugInfo ).IsEnabled );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public async Task ARowCopiesItsValueAndCopyDebugInfoCopiesTheReportInTheInterfaceLanguage( )
    {
        var copied = new List<string>( );
        var chinese = ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) );
        var page = new DiagnosticsPage( chinese, _ => Task.FromResult<DoctorReport?>( DiagnosticsSamples.Report( ) ), Record( copied ) );
        var window = Show( page );
        try
        {
            await Until( ( ) => Button( window, DiagnosticsNames.CopyDebugInfo ).IsEnabled );

            AboutWindowTests.Click( Button( window, DiagnosticsNames.RowCopy( DoctorSectionId.Build, 1 ) ) );
            AboutWindowTests.Click( Button( window, DiagnosticsNames.CopyDebugInfo ) );
            await Until( ( ) => copied.Count == 2 );

            Assert.Equal( "3e09831f79b3898e161dffcb6f60b8ec852a84be", copied[0] );
            Assert.Equal( DoctorTextReport.Format( DiagnosticsSamples.Report( ), new SimplifiedChineseDoctorText( ) ), copied[1] );
            Assert.StartsWith( "4 项需要查看\nWayscriber 诊断 · 生成于 2026-10-29 09:30:15 UTC\n", copied[1] );
            Assert.Equal( "正在运行，进程 4242，已运行 2 小时 5 分", Value( window, DoctorSectionId.Background, 1 ) );
            Assert.Equal( "复制提交", ToolTip.GetTip( Button( window, DiagnosticsNames.RowCopy( DoctorSectionId.Build, 1 ) ) ) );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public async Task RefreshReadsAgainAndAFailureSaysWhyWithRefreshStillAvailable( )
    {
        var reads = 0;

        Task<DoctorReport?> Read( CancellationToken stop )
        {
            if ( Interlocked.Increment( ref reads ) == 1 )
            {
                return Task.FromResult<DoctorReport?>( DiagnosticsSamples.Report( ) );
            }

            return Task.FromException<DoctorReport?>( new IOException( "boom" ) );
        }

        var page = new DiagnosticsPage( ConfiguratorText.English, Read );

        var window = Show( page );
        try
        {
            await Until( ( ) => Status( window ) == "Generated 2026-10-29 09:30:15 UTC" );

            AboutWindowTests.Click( Button( window, DiagnosticsNames.Refresh ) );
            await Until( ( ) => Status( window ) == "Diagnostics could not be collected: boom" );

            Assert.Equal( 2, reads );
            Assert.True( Button( window, DiagnosticsNames.Refresh ).IsEnabled );
            Assert.Equal( "v5", Value( window, DoctorSectionId.Wayland, 1 ) );
        }
        finally
        {
            window.Close( );
        }
    }

    /// <summary>A read that fails in a way the page did not expect says why, as an expected failure does, rather than ending Settings.</summary>
    [AvaloniaFact]
    public async Task AReadThatFailsUnexpectedlySaysWhyWithRefreshStillAvailable( )
    {
        var page = new DiagnosticsPage( ConfiguratorText.English, _ => Task.FromException<DoctorReport?>( new NotSupportedException( "unexpected" ) ) );
        var window = Show( page );
        try
        {
            await Until( ( ) => Status( window ) == "Diagnostics could not be collected: unexpected" );

            Assert.True( Button( window, DiagnosticsNames.Refresh ).IsEnabled );
            Assert.False( Button( window, DiagnosticsNames.CopyDebugInfo ).IsEnabled );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public async Task ComingBackBeforeTheCancelledFirstReadEndsReadsAgainAndIgnoresTheLateAnswer( )
    {
        var first = new TaskCompletionSource<DoctorReport?>( TaskCreationOptions.RunContinuationsAsynchronously );
        var reads = 0;

        Task<DoctorReport?> Read( CancellationToken stop )
        {
            if ( Interlocked.Increment( ref reads ) == 1 )
            {
                return first.Task;
            }

            return Task.FromResult<DoctorReport?>( DiagnosticsSamples.Report( ) );
        }

        var page = new DiagnosticsPage( ConfiguratorText.English, Read );
        var window = Show( page );
        try
        {
            var host = ( ScrollViewer ) window.Content!;
            await Until( ( ) => reads == 1 );
            host.Content = null;
            host.Content = page.View;
            await Until( ( ) => Status( window ) == "Generated 2026-10-29 09:30:15 UTC" );

            first.SetResult( null );
            await AboutWindowTests.Settle( );
            await AboutWindowTests.Settle( );

            Assert.Equal( 2, reads );
            Assert.Equal( "Generated 2026-10-29 09:30:15 UTC", Status( window ) );
            Assert.True( Button( window, DiagnosticsNames.CopyDebugInfo ).IsEnabled );
        }
        finally
        {
            window.Close( );
        }
    }

    /// <summary>
    /// The status line says what the newest read is doing: a read that leaving the page replaced and that fails afterwards says nothing over
    /// the newer read's "Collecting…", nor over the report that read brings.
    /// </summary>
    [AvaloniaFact]
    public async Task AReplacedReadThatFailsLateLeavesTheNewerReadsStatus( )
    {
        var first = new TaskCompletionSource<DoctorReport?>( TaskCreationOptions.RunContinuationsAsynchronously );
        var second = new TaskCompletionSource<DoctorReport?>( TaskCreationOptions.RunContinuationsAsynchronously );
        var reads = 0;

        Task<DoctorReport?> Read( CancellationToken stop )
        {
            if ( Interlocked.Increment( ref reads ) == 1 )
            {
                return first.Task;
            }

            return second.Task;
        }

        var page = new DiagnosticsPage( ConfiguratorText.English, Read );
        var window = Show( page );
        try
        {
            var host = ( ScrollViewer ) window.Content!;
            await Until( ( ) => reads == 1 );
            host.Content = null;
            host.Content = page.View;
            await Until( ( ) => reads == 2 );

            first.SetException( new InvalidOperationException( "late" ) );
            await AboutWindowTests.Settle( );
            await AboutWindowTests.Settle( );
            Assert.Equal( "Collecting diagnostics…", Status( window ) );

            second.SetResult( DiagnosticsSamples.Report( ) );
            await Until( ( ) => Status( window ) == "Generated 2026-10-29 09:30:15 UTC" );
        }
        finally
        {
            window.Close( );
        }
    }

    /// <summary>
    /// A refresh that leaving the page cancelled leaves the report shown before it. Coming back, the status says when that report was made
    /// again once the cancelled read ends, rather than reading on as loading, and its late answer is dropped.
    /// </summary>
    [AvaloniaFact]
    public async Task ARefreshCancelledByLeavingThePageShowsWhenTheKeptReportWasMade( )
    {
        var second = new TaskCompletionSource<DoctorReport?>( TaskCreationOptions.RunContinuationsAsynchronously );
        var reads = 0;

        Task<DoctorReport?> Read( CancellationToken stop )
        {
            if ( Interlocked.Increment( ref reads ) == 1 )
            {
                return Task.FromResult<DoctorReport?>( DiagnosticsSamples.Report( ) );
            }

            return second.Task;
        }

        var page = new DiagnosticsPage( ConfiguratorText.English, Read );
        var window = Show( page );
        try
        {
            await Until( ( ) => Status( window ) == "Generated 2026-10-29 09:30:15 UTC" );
            AboutWindowTests.Click( Button( window, DiagnosticsNames.Refresh ) );
            await Until( ( ) => reads == 2 );
            Assert.Equal( "Collecting diagnostics…", Status( window ) );

            var host = ( ScrollViewer ) window.Content!;
            host.Content = null;
            host.Content = page.View;
            second.SetResult( DiagnosticsSamples.Report( ) );
            await Until( ( ) => Button( window, DiagnosticsNames.Refresh ).IsEnabled );

            Assert.Equal( 2, reads );
            Assert.Equal( "Generated 2026-10-29 09:30:15 UTC", Status( window ) );
            Assert.True( Button( window, DiagnosticsNames.CopyDebugInfo ).IsEnabled );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public async Task WithoutAReportThePageSaysWhereToGetOneAndCannotCopy( )
    {
        var window = Show( new DiagnosticsPage( ConfiguratorText.English, _ => Task.FromResult<DoctorReport?>( null ) ) );
        try
        {
            await Until( ( ) => Button( window, DiagnosticsNames.Refresh ).IsEnabled );

            Assert.Equal( "Settings could not get a report from the wayscriber executable beside it. Run wayscriber --doctor in a terminal.",
                Status( window ) );

            Assert.False( Button( window, DiagnosticsNames.CopyDebugInfo ).IsEnabled );
            Assert.Empty( AboutWindowTests.Find<StackPanel>( window, DiagnosticsNames.Sections ).Children );
        }
        finally
        {
            window.Close( );
        }
    }

    /// <summary>Without frame readings the performance card says so in its row and keeps no empty graph below it; readings show the graph.</summary>
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ThePerformanceGraphShowsOnlyWithFrameReadings( bool readings )
    {
        var report = DiagnosticsSamples.Report( );
        if ( readings )
        {
            report = report with { Performance = new( [new( 0, 2, 3, 4 )], 16.67, 100, 80 ) };
        }

        var window = Show( new DiagnosticsPage( ConfiguratorText.English, _ => Task.FromResult<DoctorReport?>( report ) ) );
        try
        {
            await Until( ( ) => Button( window, DiagnosticsNames.CopyDebugInfo ).IsEnabled );

            Assert.Equal( readings, AboutWindowTests.Find<Control>( window, DiagnosticsNames.PerformanceGraph ).IsEffectivelyVisible );
        }
        finally
        {
            window.Close( );
        }
    }

    [Fact]
    public void TheSectionOpensFromTheCommandLineAndIsFoundBySearch( )
    {
        var launch = CompanionLaunch.Parse( ["--section", "diagnostics"], null );
        var groups = SettingsSearch.Find( new AppConfig( ), "debug info", ConfiguratorText.English );
        var chinese = SettingsSearch.Find( new AppConfig( ), "诊断", ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) ) );

        Assert.Equal( "diagnostics", Assert.IsType<CompanionLaunch.Editor>( launch ).Section );
        Assert.Equal( "Diagnostics", Assert.Single( groups, group => group.Section == "diagnostics" ).Title );
        Assert.Contains( chinese, group => group.Section == "diagnostics" );
    }

    private static Window Show( DiagnosticsPage page )
    {
        var window = new Window { Width = 960, Height = 900, Content = new ScrollViewer { Content = page.View } };
        window.Show( );
        window.UpdateLayout( );

        return window;
    }

    private static Func<TopLevel?, string, Task> Record( List<string> copied ) => ( _, text ) =>
    {
        copied.Add( text );

        return Task.CompletedTask;
    };

    private static Button Button( Window window, string name ) => AboutWindowTests.Find<Button>( window, name );

    private static string? Status( Window window ) => AboutWindowTests.Find<TextBlock>( window, DiagnosticsNames.Status ).Text;

    private static string? Value( Window window, DoctorSectionId section, int row ) =>
        AboutWindowTests.Find<SelectableTextBlock>( window, DiagnosticsNames.RowValue( section, row ) ).Text;

    private static async Task Until( Func<bool> condition )
    {
        for ( var attempt = 0; attempt < 500 && !condition( ); attempt++ )
        {
            Dispatcher.UIThread.RunJobs( );
            await Task.Delay( 10, TestContext.Current.CancellationToken );
        }

        Assert.True( condition( ) );
    }
}
