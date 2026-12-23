using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Foundation;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator;

internal sealed partial class DiagnosticsPage
{
    private readonly StackPanel _banner = new( ) { Spacing = CompanionTheme.Unit };

    private readonly Dictionary<(DoctorSectionId Section, int Row), (Border Target, SelectableTextBlock Value)> _rows = [];

    private void ShowSummary( DoctorReport report )
    {
        var summary = DoctorSummary.Build( report, _text.Report );
        _banner.Children.Clear( );
        _banner.Children.Add( new TextBlock
        {
            Name = DiagnosticsNames.Summary,
            Text = summary.Line,
            FontSize = CompanionTheme.Type.Title.Size,
            TextWrapping = TextWrapping.Wrap,
            Foreground = summary.Issues.IsEmpty ? CompanionTheme.Brushes.Success.Foreground : CompanionTheme.Brushes.Warning.Foreground
        } );

        var links = new WrapPanel { ItemSpacing = CompanionTheme.Unit, LineSpacing = CompanionTheme.Unit };
        foreach ( var issue in summary.Issues )
        {
            var link = new Button
            {
                Name = DiagnosticsNames.IssueLink( issue.Section, issue.Row ),
                Content = issue.Label,
                Theme = CompanionTheme.Kit.GhostButton
            };
            link.Click += ( _, _ ) => RevealRow( issue.Section, issue.Row );
            links.Children.Add( link );
        }

        _banner.Children.Add( links );
    }

    private void RevealRow( DoctorSectionId section, int index )
    {
        if ( _rows.TryGetValue( (section, index), out var row ) )
        {
            PageScroll.BringIntoView( row.Target );
            RowSpotlight.Show( row.Target );
        }
    }

    /// <summary>Brings a row of the report into view and spotlights it; with no report yet, the row waits for the next read.</summary>
    internal void Reveal( string key )
    {
        Go( new DiagnosticsReportEvent.RevealAsked( key ) );
        if ( _state.ShownReport is null )
        {
            return;
        }

        if ( key == DiagnosticsNames.CommandsKey )
        {
            RevealRow( DoctorSectionId.CommandsReceived, 0 );
        }
        else if ( key == DiagnosticsNames.PerformanceKey )
        {
            RevealRow( DoctorSectionId.Performance, 0 );
        }
        else
        {
            PageScroll.BringIntoView( _banner );
            RowSpotlight.Show( _banner );
        }
    }

    private void AddFix( Grid grid, DoctorSectionId section, int index, DoctorFix fix )
    {
        if ( fix == DoctorFix.None )
        {
            return;
        }

        var button = new Button
        {
            Name = DiagnosticsNames.RowFix( section, index ),
            Content = fix == DoctorFix.Keybindings ? _text.OpenKeybindings : _text.SetUp,
            Theme = CompanionTheme.Kit.GhostButton,
            IsEnabled = _navigate is not null,
            VerticalAlignment = VerticalAlignment.Center
        };
        button.Click += ( _, _ ) => _navigate?.Invoke( fix );
        Grid.SetColumn( button, LocalNames.FixColumn );
        grid.Children.Add( button );
    }

    private Control SectionTitle( DoctorSection section )
    {
        var title = SettingsLayout.CardTitle( section.Title );
        if ( section.Id != DoctorSectionId.CommandsReceived )
        {
            return title;
        }

        var clear = new Button
        {
            Name = DiagnosticsNames.ClearCommands,
            Content = _text.Clear,
            Theme = CompanionTheme.Kit.GhostButton,
            IsEnabled = _state.ShownReport?.CommandsReceived.State == ReceivedCommandsState.Available
        };
        clear.Click += async ( _, _ ) => await ClearCommandsAsync( clear );

        return new WrapPanel { ItemSpacing = CompanionTheme.Unit, Children = { title, clear } };
    }

    private async Task ClearCommandsAsync( Button button )
    {
        if ( _state.Showing is not { } shown )
        {
            return;
        }

        button.IsEnabled = false;
        try
        {
            var result = await _clear( CancellationToken.None );

            // A performance reading while Clear runs changes the report in place and keeps its read; only a newer read replaces it.
            var before = _state;
            Go( new DiagnosticsReportEvent.CommandsCleared( shown.Read, result ) );
            if ( !ReferenceEquals( before, _state ) && _state.ShownReport is { } cleared )
            {
                _failure = null;
                ShowReport( cleared );
            }
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            _failure = _text.ClearFailed;
            await Console.Error.WriteLineAsync( error.ToString( ) );
            button.IsEnabled = true;
        }

        ShowStatus( );
    }
}

file static class LocalNames
{
    internal const int FixColumn = 4;
}
