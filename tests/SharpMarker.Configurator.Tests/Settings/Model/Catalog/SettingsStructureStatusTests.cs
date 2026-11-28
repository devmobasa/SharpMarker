using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator.Tests;

public sealed class SettingsStructureStatusTests
{
    [AvaloniaFact]
    public async Task ChineseSidebarStatusFitsInsideItsSectionWithoutClipping( )
    {
        await SettingsWindowTests.With( async ( _, document, _ ) =>
        {
            var text = ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) );
            var window = new EditorWindow( document, text )
            {
                DiagnosticsSource = _ => Task.FromResult<DoctorReport?>( DiagnosticsSamples.Report( ) )
            };

            window.Show( );
            try
            {
                await AboutWindowTests.Settle( );
                foreach ( var section in new[] { "background", "keybindings", "diagnostics" } )
                {
                    var status = Status( window, section );
                    var item = status.GetVisualAncestors( ).OfType<ListBoxItem>( ).First( );
                    EditorTests.Sections( window ).ScrollIntoView( item );
                    await AboutWindowTests.Settle( );
                    var origin = status.TranslatePoint( default, item )!.Value;
                    Assert.True( status.IsEffectivelyVisible, section + ": " + AutomationProperties.GetName( status ) );
                    Assert.True( origin.Y >= 0, section );
                    Assert.True( origin.Y + status.Bounds.Height <= item.Bounds.Height, section );
                }
            }
            finally
            {
                window.Close( );
            }
        } );
    }

    [AvaloniaFact]
    public async Task SidebarShowsReadingsWithoutPollingAndRefreshesOnRequest( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            var reads = 0;
            var sample = DiagnosticsSamples.Report( );
            window.DiagnosticsSource = _ =>
            {
                reads++;

                return Task.FromResult<DoctorReport?>( sample );
            };

            window.RefreshSidebarStatus( );
            await AboutWindowTests.Settle( );
            Assert.Equal( 1, reads );
            Assert.Equal( "Running", AutomationProperties.GetName( Status( window, "background" ) ) );
            Assert.Equal( "1 key taken by Hyprland", AutomationProperties.GetName( Status( window, "keybindings" ) ) );
            var warnings = DoctorSummary.Build( sample, new EnglishDoctorText( ) ).Issues.Length;
            Assert.Equal( ConfiguratorText.English.Structure.Warnings( warnings ), AutomationProperties.GetName( Status( window, "diagnostics" ) ) );
            var timerFired = false;
            using var timer = DispatcherTimer.RunOnce( ( ) => timerFired = true, TimeSpan.FromMinutes( 9 ) );
            AdvanceDispatcherTimers( TimeSpan.FromMinutes( 10 ) );
            Assert.True( timerFired );
            Assert.Equal( 1, reads );
            document.Update( config => config with
            {
                Keybindings = config.Keybindings
                    .SetItem( new( CommandIds.ToolPen ), ["Ctrl+Alt+Shift+K"] )
                    .SetItem( new( "tool.eraser" ), ["Ctrl+Alt+Shift+K"] )
            } );

            window.Rebuild( );
            Assert.Equal( "1 conflict · 1 key taken by Hyprland", AutomationProperties.GetName( Status( window, "keybindings" ) ) );
            Assert.Equal( 1, reads );
            sample = sample with
            {
                Background = sample.Background with
                {
                    Daemon = new( false, null, null ),
                    Service = sample.Background.Service with { UnitFile = SharpMarker.Services.Integration.SetupFileState.NotInstalled }
                }
            };
            window.RefreshSidebarStatus( );
            Assert.Equal( 2, reads );
            Assert.Equal( "Not installed", AutomationProperties.GetName( Status( window, "background" ) ) );
        } );
    }

    [AvaloniaFact]
    public async Task OpeningReadsSidebarStatusBeforeAnyPageVisit( )
    {
        await SettingsWindowTests.With( async ( _, document, _ ) =>
        {
            var reads = 0;
            var window = new EditorWindow( document, ConfiguratorText.English )
            {
                DiagnosticsSource = _ =>
                {
                    reads++;

                    return Task.FromResult<DoctorReport?>( DiagnosticsSamples.Report( ) );
                }
            };

            window.Show( );
            try
            {
                await AboutWindowTests.Settle( );
                Assert.Equal( 1, reads );
                Assert.Equal( "Running", AutomationProperties.GetName( Status( window, "background" ) ) );
                NotifyPlatform( window, nameof( Window.Deactivated ) );
                NotifyPlatform( window, nameof( Window.Activated ) );
                await AboutWindowTests.Settle( );
                Assert.Equal( 2, reads );
            }
            finally
            {
                window.Close( );
            }
        } );
    }

    [AvaloniaFact]
    public async Task RapidFocusRegainsCancelThePreviousReadAndKeepOneReadInFlight( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            var active = 0;
            var maximum = 0;
            var reads = new List<CancellationToken>( );
            window.DiagnosticsSource = token =>
            {
                reads.Add( token );
                active++;
                maximum = Math.Max( maximum, active );
                var pending = new TaskCompletionSource<DoctorReport?>( );
                token.Register( ( ) =>
                {
                    active--;
                    pending.TrySetCanceled( token );
                } );

                return pending.Task;
            };
            NotifyPlatform( window, nameof( Window.Deactivated ) );
            NotifyPlatform( window, nameof( Window.Activated ) );
            NotifyPlatform( window, nameof( Window.Deactivated ) );
            NotifyPlatform( window, nameof( Window.Activated ) );
            await AboutWindowTests.Settle( );
            Assert.Equal( 2, reads.Count );
            Assert.True( reads[0].IsCancellationRequested );
            Assert.False( reads[1].IsCancellationRequested );
            Assert.Equal( 1, active );
            Assert.Equal( 1, maximum );
        } );
    }

    /// <summary>
    /// Each reading waits for the one before it to finish. A reading that fails delivers nothing and must not fail the ones after it: the
    /// next request still reads, and its report shows on the dots.
    /// </summary>
    [AvaloniaFact]
    public async Task AFailedSidebarReadingDoesNotStopTheNextOne( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            var reads = 0;
            window.DiagnosticsSource = _ => reads++ == 0
                ? Task.FromException<DoctorReport?>( new InvalidOperationException( "The doctor failed." ) )
                : Task.FromResult<DoctorReport?>( DiagnosticsSamples.Report( ) );

            window.RefreshSidebarStatus( );
            await AboutWindowTests.Settle( );
            window.RefreshSidebarStatus( );
            await AboutWindowTests.Settle( );

            Assert.Equal( 2, reads );
            Assert.Equal( "Running", AutomationProperties.GetName( Status( window, "background" ) ) );
        } );
    }

    [AvaloniaFact]
    public async Task LateSidebarReadingsCannotReplaceANewerReadingAndClosingCancelsTheReader( )
    {
        var older = new TaskCompletionSource<DoctorReport?>( TaskCreationOptions.RunContinuationsAsynchronously );
        var newer = new TaskCompletionSource<DoctorReport?>( TaskCreationOptions.RunContinuationsAsynchronously );
        var stop = CancellationToken.None;
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            window.DiagnosticsSource = _ => Task.FromResult<DoctorReport?>( DiagnosticsSamples.Report( ) );
            window.RefreshSidebarStatus( );
            await AboutWindowTests.Settle( );
            Assert.Equal( "Running", AutomationProperties.GetName( Status( window, "background" ) ) );

            var reads = 0;
            window.DiagnosticsSource = token =>
            {
                stop = token;

                return reads++ == 0 ? older.Task : newer.Task;
            };

            window.RefreshSidebarStatus( );
            window.RefreshSidebarStatus( );
            Assert.True( stop.IsCancellationRequested );
            var sample = DiagnosticsSamples.Report( );
            older.SetResult( sample with
            {
                Background = sample.Background with
                {
                    Daemon = new( false, null, null ),
                    Service = sample.Background.Service with { UnitFile = SharpMarker.Services.Integration.SetupFileState.NotInstalled }
                }
            } );
            await AboutWindowTests.Settle( );
            Assert.Equal( "Running", AutomationProperties.GetName( Status( window, "background" ) ) );
            newer.SetResult( DiagnosticsSamples.Report( ) );
            await AboutWindowTests.Settle( );
            Assert.Equal( "Running", AutomationProperties.GetName( Status( window, "background" ) ) );
            Assert.False( stop.IsCancellationRequested );
        } );

        Assert.True( stop.IsCancellationRequested );
    }

    [AvaloniaFact]
    public async Task ClickPreviewStopsOffPageAndWithReducedMotionAndRebuildDisposesTheOldTimer( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, "clickHighlight" );
            await AboutWindowTests.Settle( );
            var preview = window.GetVisualDescendants( ).OfType<ChromePreviewRow>( ).Single( );
            Assert.True( preview.IsAnimationRunning );
            Assert.True( preview.RenderCount > 0 );
            window.ApplyReducedMotion( true );
            Assert.False( preview.IsAnimationRunning );
            window.ApplyReducedMotion( false );
            Assert.True( preview.IsAnimationRunning );
            window.WindowState = WindowState.Minimized;
            Assert.False( preview.IsAnimationRunning );
            window.WindowState = WindowState.Normal;
            Assert.True( preview.IsAnimationRunning );
            EditorTests.SelectSection( window, "session" );
            Assert.False( preview.IsAnimationRunning );
            document.Update( config => config with { Ui = config.Ui with { ReducedMotion = ReducedMotion.On } } );
            window.Rebuild( );
            EditorTests.SelectSection( window, "clickHighlight" );
            await AboutWindowTests.Settle( );
            var still = window.GetVisualDescendants( ).OfType<ChromePreviewRow>( ).Single( );
            Assert.False( still.IsAnimationRunning );
            Assert.True( still.RenderCount > 0 );
            Assert.False( preview.IsAnimationRunning );
        } );
    }

    [AvaloniaFact]
    public async Task ScrollingThePreviewOutsideTheViewportStopsAnimationAndScrollingBackResumesIt( )
    {
        using var renderer = new StylePreviewRenderer( );
        var text = ConfiguratorText.English;
        using var preview = new ChromePreviewRow( "preview", ChromePreviewKind.ClickHighlight, ( ) => new( ), ( ) => renderer,
            text.Structure, text.Previews, ( ) => false, text.ChromePreviews );
        var page = new ScrollViewer { Content = new StackPanel { Children = { preview, new Border { Height = 1000 } } } };
        var window = new Window { Content = page, Width = 640, Height = 400 };
        window.Show( );
        window.UpdateLayout( );
        try
        {
            await AboutWindowTests.Settle( );
            Assert.True( preview.IsAnimationRunning );
            page.Offset = new( 0, page.Extent.Height );
            window.UpdateLayout( );
            await AboutWindowTests.Settle( );
            Assert.True( preview.TranslatePoint( default, page )!.Value.Y + preview.Bounds.Height <= 0 );
            Assert.False( preview.IsAnimationRunning );
            page.Offset = default;
            window.UpdateLayout( );
            await AboutWindowTests.Settle( );
            Assert.True( preview.IsAnimationRunning );
        }
        finally
        {
            window.Close( );
        }

        Assert.False( preview.IsAnimationRunning );
    }

    /// <summary>
    /// Promotes real Avalonia timers at a future deadline, then restores the clock before their handlers reschedule. Avalonia 12.2.0
    /// reads the dispatcher's clock as its implementation's time plus a private offset, so moving the offset moves the clock.
    /// </summary>
    private static void AdvanceDispatcherTimers( TimeSpan elapsed )
    {
        var dispatcher = Dispatcher.UIThread;
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var field = typeof( Dispatcher ).GetField( "_clockOffset", flags )!;
        var offset = ( long ) field.GetValue( dispatcher )!;
        try
        {
            field.SetValue( dispatcher, offset + ( long ) elapsed.TotalMilliseconds );
            typeof( Dispatcher ).GetMethod( "PromoteTimers", flags )!.Invoke( dispatcher, null );
        }
        finally
        {
            field.SetValue( dispatcher, offset );
        }

        dispatcher.RunJobs( );
    }

    private static void NotifyPlatform( Window window, string notification )
    {
        var property = typeof( Avalonia.Platform.IWindowBaseImpl ).GetProperty( notification );
        var callback = ( Action ) property!.GetValue( window.PlatformImpl )!;
        callback( );
    }

    private static Border Status( Window window, string section ) => AboutWindowTests.Find<Border>( window, "sidebar_status_" + section );
}
