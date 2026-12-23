using Avalonia.Controls;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Foundation;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator;

/// <summary>
/// Settings › System › Diagnostics: the <c>--doctor</c> report in cards, one per section, with a status glyph, value and copy button on
/// each row. It loads when the page first shows, off the UI thread, and again on Refresh. Copy debug info copies the text report.
/// </summary>
internal sealed partial class DiagnosticsPage : ISettingsPage
{
    private readonly DiagnosticsText _text;

    private readonly AboutText _about;

    private readonly Action<DoctorFix>? _navigate;

    private readonly Func<CancellationToken, Task<ReceivedCommandsReport>> _clear;

    private readonly Func<CancellationToken, Task<DoctorReport?>> _load;

    private readonly Func<CancellationToken, Task<FramePerformance>> _readPerformance;

    private readonly Func<TopLevel?, string, Task> _write;

    private readonly TextBlock _status = SettingsLayout.Note( "" );

    private readonly StackPanel _sections = new( ) { Name = DiagnosticsNames.Sections, Spacing = 2 * CompanionTheme.Unit };

    private readonly Button _copyAll = new( ) { Name = DiagnosticsNames.CopyDebugInfo, IsEnabled = false };

    private readonly Button _refresh = new( ) { Name = DiagnosticsNames.Refresh };

    private DiagnosticsReportState _state = new DiagnosticsReportState.Unread( null );

    /// <summary>
    /// The last failure the status line says, until the next read starts: a read that brought no report, or a Clear, a copy or a performance
    /// reading that failed.
    /// </summary>
    private string? _failure;

    /// <summary>How many reads the page has started; each report remembers the number of the read that brought it.</summary>
    private int _reads;

    /// <param name="load">Reads the report, or null when there is none; Settings reads it from the overlay executable beside it.</param>
    /// <param name="write">Puts text on the clipboard of the window that shows the page; tests record it instead.</param>
    internal DiagnosticsPage( ConfiguratorText text, Func<CancellationToken, Task<DoctorReport?>> load, Func<TopLevel?, string, Task>? write = null,
        Action<DoctorFix>? navigate = null, Func<CancellationToken, Task<ReceivedCommandsReport>>? clear = null,
        Func<CancellationToken, Task<FramePerformance>>? performance = null )
    {
        _navigate = navigate;
        _clear = clear ?? DoctorReadings.ClearCommandsAsync;
        _text = text.Diagnostics;
        _about = text.About;
        _load = load;
        _readPerformance = performance ?? (stop => DaemonCommandHistory.ReadPerformanceAsync( new AppPaths( ).StateDirectory, stop ));
        _write = write ?? WriteClipboardAsync;
        _status.Name = DiagnosticsNames.Status;
        ShowStatus( );

        var page = SettingsLayout.Page( SettingsCatalog.Title( ConfiguratorSections.Diagnostics, text ),
            SettingsCatalog.SectionDescription( ConfiguratorSections.Diagnostics, text ), Actions( ) );

        page.Children.Add( _banner );
        page.Children.Add( _status );
        page.Children.Add( _sections );
        View = page;
        View.AttachedToVisualTree += async ( _, _ ) => await LoadOnceAsync( );
        View.AttachedToVisualTree += ( _, _ ) => StartPerformance( );
        View.DetachedFromVisualTree += ( _, _ ) =>
        {
            (_state as DiagnosticsReportState.Loading)?.Stop.Cancel( );
            StopPerformance( );
        };
    }

    internal Control View { get; }

    Control ISettingsPage.View => View;

    /// <summary>Reveals a check by key, now or once a read brings the report; the page takes every key it is asked for.</summary>
    bool ISettingsPage.Reveal( string key )
    {
        Reveal( key );

        return true;
    }

    /// <summary>Copy debug info and Refresh, which wrap onto two lines when a narrow window or long captions leave no room.</summary>
    private WrapPanel Actions( )
    {
        _copyAll.Content = _text.CopyDebugInfo;
        _copyAll.Theme = CompanionTheme.Kit.PrimaryButton;
        _copyAll.Height = 4.5 * CompanionTheme.Unit;
        ToolTip.SetTip( _copyAll, _text.CopyDebugInfoHelp );
        _copyAll.Click += async ( _, _ ) => await CopyReportAsync( );

        _refresh.Content = _text.Refresh;
        _refresh.Theme = CompanionTheme.Kit.SecondaryButton;
        _refresh.Height = 4.5 * CompanionTheme.Unit;
        _refresh.Click += async ( _, _ ) => await LoadAsync( );

        return new WrapPanel { ItemSpacing = CompanionTheme.Unit, LineSpacing = CompanionTheme.Unit, Children = { _copyAll, _refresh } };
    }

    /// <summary>
    /// The first showing loads; showing the page again keeps what it read until Refresh. Leaving the page cancels a read, so a showing
    /// that finds no report and only a cancelled read starts another.
    /// </summary>
    private Task LoadOnceAsync( ) => _state.IsUnread ? LoadAsync( ) : Task.CompletedTask;

    /// <summary>Moves what the page has read on by <paramref name="change"/>; nothing else changes it.</summary>
    private void Go( DiagnosticsReportEvent change ) => _state = _state.After( change );

    private async Task LoadAsync( )
    {
        (_state as DiagnosticsReportState.Loading)?.Stop.Cancel( );
        using var loading = new CancellationTokenSource( );
        Go( new DiagnosticsReportEvent.LoadStarted( loading, ++_reads ) );
        _failure = null;
        _refresh.IsEnabled = false;
        ShowStatus( );

        var read = await ReadAsync( loading );
        Finish( loading, read );
    }

    /// <summary>
    /// The report a read brings, or none with the failure the status line then says: the executable gave no report, or the read failed. A
    /// cancelled read brings neither.
    /// </summary>
    private async Task<(DoctorReport? Report, string? Failure)> ReadAsync( CancellationTokenSource loading )
    {
        try
        {
            var report = await Task.Run( ( ) => _load( loading.Token ), loading.Token );
            if ( loading.IsCancellationRequested )
            {
                return (null, null);
            }

            return report is null ? (null, _text.Unavailable) : (report, null);
        }
        catch ( OperationCanceledException ) when ( loading.IsCancellationRequested )
        {
            return (null, null);
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            return (null, _text.LoadFailed( error.Message ));
        }
    }

    /// <summary>
    /// Only the newest read enables the page again, says its failure, and shows the report it brought with the row a reveal waited for; a
    /// replaced or cancelled one leaves the newer state and the status line alone. No report keeps what an earlier read showed.
    /// </summary>
    private void Finish( CancellationTokenSource loading, (DoctorReport? Report, string? Failure) read )
    {
        var before = _state;
        Go( new DiagnosticsReportEvent.LoadFinished( loading, read.Report ) );
        if ( ReferenceEquals( before, _state ) )
        {
            return;
        }

        _failure = read.Failure;
        _refresh.IsEnabled = true;
        _copyAll.IsEnabled = _state.ShownReport is not null;
        ShowStatus( );

        if ( read.Report is not { } report )
        {
            return;
        }

        ShowReport( report );
        if ( before.PendingReveal is { } key )
        {
            Reveal( key );
        }
    }

    /// <summary>
    /// The status line, the only place that writes it, from the state and the last failure: the failure until the next read starts, else
    /// when the shown report was made, else "Collecting…" while a read is live or before one has brought a report.
    /// </summary>
    private void ShowStatus( ) => _status.Text = StatusText( );

    private string StatusText( )
    {
        if ( _failure is { } failure )
        {
            return failure;
        }

        if ( _state is DiagnosticsReportState.Shown shown )
        {
            return Generated( shown.Report );
        }

        return _text.Loading;
    }

    private string Generated( DoctorReport report ) => _text.Report.Generated( DoctorRows.GeneratedTime( report.Generated ) );

    private void ShowReport( DoctorReport report )
    {
        _sections.Children.Clear( );
        _rows.Clear( );
        foreach ( var section in DoctorRows.Build( report, _text.Report ) )
        {
            _sections.Children.Add( section.Id == DoctorSectionId.Performance ? PerformanceCard( section, report.Performance ) : Section( section ) );
        }

        ShowSummary( report );
    }

    private async Task CopyReportAsync( )
    {
        if ( _state.ShownReport is { } report )
        {
            await CopyAsync( DoctorTextReport.Format( report, _text.Report ), _copyAll );
        }
    }
}
