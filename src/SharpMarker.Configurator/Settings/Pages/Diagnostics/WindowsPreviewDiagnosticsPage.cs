using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Foundation;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Portals;

namespace SharpMarker.Configurator;

internal sealed class WindowsPreviewDiagnosticsPage : ISettingsPage
{
    /// <summary>The Windows log the page offers: a way to open its folder, and the log whose writer status it shows. Either may be missing.</summary>
    internal sealed record LogAccess( Func<FolderRevealOutcome>? OpenFolder, WindowsRunLog? Log );

    private readonly MonitorSettingsState _owner;

    private readonly ConfiguratorText _text;

    private readonly WindowsRunLog? _log;

    private readonly SelectableTextBlock _report = new( ) { Name = "windows_preview_report", TextWrapping = TextWrapping.Wrap };

    private readonly TextBlock _status = SettingsLayout.Note( "" );

    private readonly TextBlock _writerStatus = SettingsLayout.Note( "" );

    private readonly Button _copy = new( ) { Name = DiagnosticsNames.CopyDebugInfo };

    internal WindowsPreviewDiagnosticsPage( ConfiguratorText text, MonitorSettingsState owner, LogAccess? logAccess )
    {
        var openLogFolder = logAccess?.OpenFolder;
        var log = logAccess?.Log;
        _text = text;
        _owner = owner;
        _log = log;
        _copy.Content = text.Diagnostics.CopyDebugInfo;
        _copy.Theme = CompanionTheme.Kit.PrimaryButton;
        ToolTip.SetTip( _copy, text.Diagnostics.CopyDebugInfoHelp );
        _copy.Click += async ( _, _ ) => await CopyReportAsync( );

        var page = SettingsLayout.Page( SettingsCatalog.Title( ConfiguratorSections.Diagnostics, text ), text.Diagnostics.WindowsPreviewHelp, _copy );
        page.Children.Add( new CliPathCard( text.Diagnostics.CliPath ).View );
        page.Children.Add( _report );
        page.Children.Add( _status );
        if ( openLogFolder is not null )
        {
            var open = new Button { Content = text.Diagnostics.OpenWindowsLogFolder };
            var logStatus = SettingsLayout.Note( "" );
            open.Click += ( _, _ ) => logStatus.Text = openLogFolder( ) == FolderRevealOutcome.Opened ? "" : text.Diagnostics.WindowsLogFolderUnavailable;
            page.Children.Add( open );
            page.Children.Add( logStatus );
        }

        if ( log is not null )
        {
            page.Children.Add( _writerStatus );
            log.StatusChanged += WriterStatusChanged;
            ShowWriterStatus( );
        }

        View = page;
        _owner.WindowsPreviewReportChanged += ShowReport;
        ShowReport( _owner.Discovery?.WindowsPreviewReport );
    }

    public Control View { get; }

    private void WriterStatusChanged( ) => Dispatcher.UIThread.Post( ShowWriterStatus );

    private void ShowWriterStatus( )
    {
        _writerStatus.Text = _log?.Status switch
        {
            WindowsLogStatus.Unavailable => _text.Diagnostics.WindowsLogWriterUnavailable,
            WindowsLogStatus.RotationBlocked => _text.Diagnostics.WindowsLogRotationBlocked,
            _ => ""
        };
        _writerStatus.IsVisible = _writerStatus.Text.Length != 0;
    }

    private void ShowReport( string? report )
    {
        _report.Text = report;
        _report.IsVisible = _copy.IsEnabled = !string.IsNullOrWhiteSpace( report );
        _status.Text = _report.IsVisible ? "" : _text.Diagnostics.WindowsPreviewUnavailable;
    }

    private async Task CopyReportAsync( )
    {
        if ( _report.Text is not { Length: > 0 } report )
        {
            return;
        }

        try
        {
            var clipboard = TopLevel.GetTopLevel( View )?.Clipboard;
            if ( clipboard is null )
            {
                throw new InvalidOperationException( _text.About.ClipboardUnavailable );
            }

            await clipboard.SetTextAsync( report );
            await clipboard.FlushAsync( );
            _status.Text = "";
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            _status.Text = _text.About.ClipboardUnavailable;
        }
    }

    public void Dispose( )
    {
        _owner.WindowsPreviewReportChanged -= ShowReport;
        if ( _log is not null )
        {
            _log.StatusChanged -= WriterStatusChanged;
        }
    }
}
