using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using SharpMarker.Config;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator.Tests;

public sealed class DiagnosticsFeedbackTests
{
    [AvaloniaFact]
    public async Task RepeatedCopyClicksRestoreTheDebugInfoCaption( )
    {
        var copied = new List<string>( );
        var page = new DiagnosticsPage( ConfiguratorText.English, _ => Task.FromResult<DoctorReport?>( DiagnosticsSamples.Report( ) ),
            ( _, value ) =>
            {
                copied.Add( value );

                return Task.CompletedTask;
            } );

        var window = Show( page );
        try
        {
            await Ready( window );
            var copy = AboutWindowTests.Find<Button>( window, DiagnosticsNames.CopyDebugInfo );
            var caption = copy.Content;

            AboutWindowTests.Click( copy );
            AboutWindowTests.Click( copy );

            Assert.Equal( ConfiguratorText.English.About.Copied, copy.Content );
            Assert.Equal( 2, copied.Count );
            Assert.Equal( copied[0], copied[1] );
            await Until( ( ) => Equals( caption, copy.Content ) );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public async Task BannerLinksSpotlightTheirRowsAndInlineFixesUseTheirDestination( )
    {
        var opened = new List<DoctorFix>( );
        var page = new DiagnosticsPage( ConfiguratorText.English, _ => Task.FromResult<DoctorReport?>( DiagnosticsSamples.Report( ) ),
            navigate: opened.Add );
        var window = Show( page );
        try
        {
            await Ready( window );
            var summary = DoctorSummary.Build( DiagnosticsSamples.Report( ), new EnglishDoctorText( ) );
            Assert.Equal( summary.Line, AboutWindowTests.Find<TextBlock>( window, DiagnosticsNames.Summary ).Text );
            var issue = summary.Issues.First( item => item.Fix == DoctorFix.Keybindings );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, DiagnosticsNames.IssueLink( issue.Section, issue.Row ) ) );
            var row = AboutWindowTests.Find<Border>( window, DiagnosticsNames.RowTarget( issue.Section, issue.Row ) );
            Assert.True( RowSpotlight.IsShown( row ) );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, DiagnosticsNames.RowFix( issue.Section, issue.Row ) ) );
            Assert.Equal( DoctorFix.Keybindings, Assert.Single( opened ) );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public async Task CommandsCardClearsTheDaemonAndCopyIncludesTheReceipts( )
    {
        var copied = new List<string>( );
        var clears = 0;
        var revealAreas = new List<Rect>( );
        var loading = new TaskCompletionSource<DoctorReport?>( TaskCreationOptions.RunContinuationsAsynchronously );
        var report = DiagnosticsSamples.Report( ) with
        {
            CommandsReceived = new( ReceivedCommandsState.Available,
                [new( DateTimeOffset.UnixEpoch, ReceivedCommandSource.Tray, "show_activity", null )] )
        };

        var page = new DiagnosticsPage( ConfiguratorText.English, _ => loading.Task,
            ( _, value ) =>
            {
                copied.Add( value );

                return Task.CompletedTask;
            }, clear: _ =>
            {
                clears++;

                return Task.FromResult( new ReceivedCommandsReport( ReceivedCommandsState.Available, [] ) );
            } );

        var window = Show( page );
        var clock = ManualSpotlightClock.Attach( window );
        var rowName = DiagnosticsNames.RowTarget( DoctorSectionId.CommandsReceived, 0 );
        window.AddHandler( Control.RequestBringIntoViewEvent, ( _, args ) =>
        {
            if ( args.TargetObject is Control target && target.Name == rowName )
            {
                revealAreas.Add( args.TargetRect );
            }
        }, handledEventsToo: true );

        try
        {
            await AboutWindowTests.Settle( );
            page.Reveal( DiagnosticsNames.CommandsKey );
            loading.SetResult( report );
            await Ready( window );

            var row = AboutWindowTests.Find<Border>( window, rowName );
            var layer = RowSpotlight.Of( window ).Layer;

            Assert.Equal( new Rect( row.Bounds.Size ), Assert.Single( revealAreas ) );
            Assert.True( RowSpotlight.IsShown( row ) );
            var hole = Assert.IsType<RoundedRect>( layer.Hole( ) ).Rect;
            Assert.True( hole.Contains( new Rect( row.TranslatePoint( default, layer )!.Value, row.Bounds.Size ) ) );

            clock.Advance( SpotlightTimeline.Arrival );
            await ScreenshotScales.CaptureAll( window, "diagnostics-commands-deferred-spotlight" );

            Assert.Equal( "show_activity", AboutWindowTests.Find<SelectableTextBlock>( window,
                DiagnosticsNames.RowValue( DoctorSectionId.CommandsReceived, 0 ) ).Text );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, DiagnosticsNames.CopyDebugInfo ) );
            Assert.Contains( "show_activity", Assert.Single( copied ), StringComparison.Ordinal );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, DiagnosticsNames.ClearCommands ) );
            await AboutWindowTests.Settle( );
            Assert.Equal( 1, clears );
            Assert.Equal( "No commands received yet", AboutWindowTests.Find<SelectableTextBlock>( window,
                DiagnosticsNames.RowValue( DoctorSectionId.CommandsReceived, 0 ) ).Text );
        }
        finally
        {
            window.Close( );
        }
    }

    /// <summary>
    /// A reveal asked for before the page has a report waits for the read. When that read brings no report, because it fails or finds
    /// none, the reveal is dropped: the report a later Refresh brings shows without scrolling to a row asked for long before.
    /// </summary>
    [AvaloniaTheory]
    [InlineData( true )]
    [InlineData( false )]
    public async Task ARevealWaitingForAReadThatBringsNoReportIsDropped( bool fails )
    {
        var reads = 0;
        var report = DiagnosticsSamples.Report( ) with
        {
            CommandsReceived = new( ReceivedCommandsState.Available,
                [new( DateTimeOffset.UnixEpoch, ReceivedCommandSource.Tray, "show_activity", null )] )
        };

        Task<DoctorReport?> Read( CancellationToken _ )
        {
            if ( reads++ > 0 )
            {
                return Task.FromResult<DoctorReport?>( report );
            }

            return fails ? Task.FromException<DoctorReport?>( new IOException( "offline" ) ) : Task.FromResult<DoctorReport?>( null );
        }

        var page = new DiagnosticsPage( ConfiguratorText.English, Read );
        page.Reveal( DiagnosticsNames.CommandsKey );
        var window = Show( page );
        try
        {
            await Until( ( ) => AboutWindowTests.Find<Button>( window, DiagnosticsNames.Refresh ).IsEnabled );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, DiagnosticsNames.Refresh ) );
            await Ready( window );

            Assert.Equal( 2, reads );
            Assert.False( RowSpotlight.IsShown( AboutWindowTests.Find<Border>( window,
                DiagnosticsNames.RowTarget( DoctorSectionId.CommandsReceived, 0 ) ) ) );
        }
        finally
        {
            window.Close( );
        }
    }

    /// <summary>
    /// The performance card reads the frame times every second while it shows, and the reading belongs to the report on the page. One that
    /// arrives while Clear runs leaves the report the same one, so the cleared history shows once Clear finishes and Clear works again.
    /// </summary>
    [AvaloniaFact]
    public async Task ClearShowsItsResultWhenAPerformanceReadingArrivesWhileItRuns( )
    {
        var clearing = new TaskCompletionSource<ReceivedCommandsReport>( TaskCreationOptions.RunContinuationsAsynchronously );
        var readings = 0;
        var report = DiagnosticsSamples.Report( ) with
        {
            CommandsReceived = new( ReceivedCommandsState.Available,
                [new( DateTimeOffset.UnixEpoch, ReceivedCommandSource.Tray, "show_activity", null )] ),
            Performance = new( [new( 0, 2, 3, 4 )], 16.67, 100, 80 )
        };

        Task<FramePerformance> Read( CancellationToken _ )
        {
            readings++;

            return Task.FromResult( new FramePerformance( [new( 1, 2, 3, 4 )], 16.67, 100, 80 ) );
        }

        var page = new DiagnosticsPage( ConfiguratorText.English, _ => Task.FromResult<DoctorReport?>( report ), clear: _ => clearing.Task,
            performance: Read );

        var window = new Window { Width = 960, Height = 1400, Content = new ScrollViewer { Content = page.View } };
        window.Show( );
        try
        {
            await Ready( window );
            AboutWindowTests.Find<Control>( window, DiagnosticsNames.PerformanceGraph ).BringIntoView( );
            window.UpdateLayout( );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, DiagnosticsNames.ClearCommands ) );
            await Until( ( ) => readings > 0 );

            clearing.SetResult( new ReceivedCommandsReport( ReceivedCommandsState.Available, [] ) );
            await AboutWindowTests.Settle( );

            Assert.Equal( "No commands received yet", AboutWindowTests.Find<SelectableTextBlock>( window,
                DiagnosticsNames.RowValue( DoctorSectionId.CommandsReceived, 0 ) ).Text );

            Assert.True( AboutWindowTests.Find<Button>( window, DiagnosticsNames.ClearCommands ).IsEnabled );
        }
        finally
        {
            window.Close( );
        }
    }

    /// <summary>A Clear that fails in a way the page did not expect says so in the status line; the report and Clear stay.</summary>
    [AvaloniaFact]
    public async Task AClearThatFailsUnexpectedlySaysSoAndKeepsTheReport( )
    {
        var report = DiagnosticsSamples.Report( ) with
        {
            CommandsReceived = new( ReceivedCommandsState.Available,
                [new( DateTimeOffset.UnixEpoch, ReceivedCommandSource.Tray, "show_activity", null )] )
        };

        var page = new DiagnosticsPage( ConfiguratorText.English, _ => Task.FromResult<DoctorReport?>( report ),
            clear: _ => Task.FromException<ReceivedCommandsReport>( new NotSupportedException( "history gone" ) ) );

        var window = Show( page );
        try
        {
            await Ready( window );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, DiagnosticsNames.ClearCommands ) );
            await Until( ( ) => Status( window ) == "Could not clear the received commands." );

            Assert.True( AboutWindowTests.Find<Button>( window, DiagnosticsNames.ClearCommands ).IsEnabled );
            Assert.True( AboutWindowTests.Find<Button>( window, DiagnosticsNames.CopyDebugInfo ).IsEnabled );
        }
        finally
        {
            window.Close( );
        }
    }

    /// <summary>
    /// A Clear that fails says that the Clear failed, not that the report could not be collected, while the report it was asked on stays; the
    /// next read's report puts the line back to when it was made.
    /// </summary>
    [AvaloniaFact]
    public async Task AFailedClearSaysTheClearFailedAndTheNextReadReplacesIt( )
    {
        var report = DiagnosticsSamples.Report( ) with
        {
            CommandsReceived = new( ReceivedCommandsState.Available,
                [new( DateTimeOffset.UnixEpoch, ReceivedCommandSource.Tray, "show_activity", null )] )
        };

        var page = new DiagnosticsPage( ConfiguratorText.English, _ => Task.FromResult<DoctorReport?>( report ),
            clear: _ => Task.FromException<ReceivedCommandsReport>( new IOException( "busy" ) ) );

        var window = Show( page );
        try
        {
            await Ready( window );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, DiagnosticsNames.ClearCommands ) );
            await Until( ( ) => Status( window ) != "Generated 2026-10-29 09:30:15 UTC" );
            Assert.Equal( "Could not clear the received commands.", Status( window ) );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, DiagnosticsNames.Refresh ) );
            await Until( ( ) => Status( window ) == "Generated 2026-10-29 09:30:15 UTC" );
        }
        finally
        {
            window.Close( );
        }
    }

    /// <summary>A performance reading that fails in a way the page did not expect says so in the status line, and the page stays.</summary>
    [AvaloniaFact]
    public async Task APerformanceReadingThatFailsUnexpectedlySaysSo( )
    {
        var report = DiagnosticsSamples.Report( ) with { Performance = new( [new( 0, 2, 3, 4 )], 16.67, 100, 80 ) };
        var page = new DiagnosticsPage( ConfiguratorText.English, _ => Task.FromResult<DoctorReport?>( report ),
            performance: _ => Task.FromException<FramePerformance>( new NotSupportedException( "ring gone" ) ) );

        var window = new Window { Width = 960, Height = 1400, Content = new ScrollViewer { Content = page.View } };
        window.Show( );
        try
        {
            await Ready( window );
            AboutWindowTests.Find<Control>( window, DiagnosticsNames.PerformanceGraph ).BringIntoView( );
            window.UpdateLayout( );
            await Until( ( ) => Status( window ) == "Could not read the frame times." );

            Assert.True( AboutWindowTests.Find<Button>( window, DiagnosticsNames.Refresh ).IsEnabled );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public async Task PerformanceRefreshKeepsControlsAndCopiesTheCurrentValue( )
    {
        var copied = new List<string>( );
        var report = DiagnosticsSamples.Report( ) with { Performance = new( [new( 0, 2, 3, 4 )], 16.67, 100, 80 ) };
        var latest = new FramePerformance( [new( 1, 2, 6, 8 )], 16.67, 100, 80 );
        var page = new DiagnosticsPage( ConfiguratorText.English, _ => Task.FromResult<DoctorReport?>( report ),
            ( _, value ) =>
            {
                copied.Add( value );

                return Task.CompletedTask;
            }, performance: _ => Task.FromResult( latest ) );

        var window = new Window { Width = 960, Height = 1400, Content = new ScrollViewer { Content = page.View } };
        window.Show( );
        try
        {
            await Ready( window );
            var graph = AboutWindowTests.Find<Control>( window, DiagnosticsNames.PerformanceGraph );
            graph.BringIntoView( );
            window.UpdateLayout( );

            var copyName = DiagnosticsNames.RowCopy( DoctorSectionId.Performance, 0 );
            var valueName = DiagnosticsNames.RowValue( DoctorSectionId.Performance, 0 );
            var copy = AboutWindowTests.Find<Button>( window, copyName );
            var value = AboutWindowTests.Find<SelectableTextBlock>( window, valueName );

            var focused = copy.Focus( );

            Assert.True( focused );

            value.SelectionEnd = 1;

            await Until( ( ) => AboutWindowTests.Find<SelectableTextBlock>( window, valueName ).Text == "6.00 ms" );
            AboutWindowTests.Click( copy );

            Assert.Same( value, AboutWindowTests.Find<SelectableTextBlock>( window, valueName ) );
            Assert.Same( copy, AboutWindowTests.Find<Button>( window, copyName ) );
            Assert.True( copy.IsFocused );
            Assert.Equal( 1, value.SelectionEnd );
            Assert.Equal( "6.00 ms", Assert.Single( copied ) );
        }
        finally
        {
            window.Close( );
        }
    }

    [Theory]
    [InlineData( UiLanguageNames.English, "commands received" )]
    [InlineData( UiLanguageNames.SimplifiedChinese, "commands received" )]
    [InlineData( UiLanguageNames.SimplifiedChinese, "收到的命令" )]
    public void CommandsCardIsSearchableInTheSelectedLanguageAndEnglish( string language, string query )
    {
        var text = ConfiguratorLanguage.Resolve( language );
        var result = Assert.Single( SettingsSearch.Find( new AppConfig( ), query, text )
            .SelectMany( group => group.Results ), item => item.Key == DiagnosticsNames.CommandsKey );
        Assert.Equal( ConfiguratorSections.Diagnostics, result.Section );
        Assert.Equal( text.Diagnostics.CommandsSearch.Title, result.Label );
    }

    private static Window Show( DiagnosticsPage page )
    {
        var window = new Window { Width = 960, Height = 760, Content = new ScrollViewer { Content = page.View } };
        window.Show( );

        return window;
    }

    private static string Status( Window window ) => AboutWindowTests.Find<TextBlock>( window, DiagnosticsNames.Status ).Text ?? "";

    private static async Task Until( Func<bool> ready )
    {
        // Long enough for the performance card's one-second poll to come round more than once.
        for ( var index = 0; index < 300 && !ready( ); index++ )
        {
            await AboutWindowTests.Settle( );
            await Task.Delay( 10, TestContext.Current.CancellationToken );
        }

        Assert.True( ready( ) );
    }

    private static async Task Ready( Window window )
    {
        for ( var index = 0; index < 100; index++ )
        {
            await AboutWindowTests.Settle( );
            if ( AboutWindowTests.Find<Button>( window, DiagnosticsNames.CopyDebugInfo ).IsEnabled )
            {
                return;
            }

            await Task.Delay( 10, TestContext.Current.CancellationToken );
        }

        Assert.Fail( "The diagnostics report did not finish loading." );
    }
}
