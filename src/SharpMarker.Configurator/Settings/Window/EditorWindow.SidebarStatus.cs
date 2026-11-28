using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Integration;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Configurator;

public sealed partial class EditorWindow
{
    private readonly Dictionary<string, Border> _sidebarStatuses = [];

    /// <summary>The doctor reading behind the sidebar's dots: one at a time, and only the newest counts.</summary>
    private readonly LatestRead<DoctorReport?> _sidebarRead;

    private DoctorReport? _sidebarReport;

    private bool _sidebarWasDeactivated;

    private Control SectionWithStatus( string section, string title )
    {
        var count = _sidebar.CountedSection( section, title );
        if ( section is not (ConfiguratorSections.Background or ConfiguratorSections.Keybindings or ConfiguratorSections.Diagnostics) )
        {
            return count;
        }

        var status = new Border
        {
            Name = SidebarStatusName( section ),
            Background = CompanionTheme.Brushes.TextFaint,
            Width = LocalNames.StatusDiameter,
            Height = LocalNames.StatusDiameter,
            CornerRadius = new CornerRadius( LocalNames.StatusDiameter / 2 ),
            Margin = new Thickness( LocalNames.StatusGap, 0 ),
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false
        };

        _sidebarStatuses[section] = status;
        UpdateSidebarStatus( );

        count.ColumnDefinitions = new ColumnDefinitions( "*,Auto,Auto" );
        Grid.SetColumn( count.Children[1], 2 );
        Grid.SetColumn( status, 1 );
        count.Children.Add( status );

        return count;
    }

    internal static string SidebarStatusName( string section ) => LocalNames.StatusPrefix + section;

    private void ListenForSidebarStatus( )
    {
        Opened += ( _, _ ) => RefreshSidebarStatus( );
        Deactivated += ( _, _ ) => _sidebarWasDeactivated = true;
        Activated += ( _, _ ) =>
        {
            if ( _sidebarWasDeactivated )
            {
                _sidebarWasDeactivated = false;
                RefreshSidebarStatus( );
            }
        };
        Closed += ( _, _ ) =>
        {
            _sidebarRead.Dispose( );
            if ( _hyprland is not null )
            {
                _hyprland.Changed -= UpdateSidebarStatus;
            }
        };

        if ( _hyprland is not null )
        {
            _hyprland.Changed += UpdateSidebarStatus;
        }
    }

    /// <summary>Reads once on opening or focus regain. A late report cannot replace a newer reading.</summary>
    internal void RefreshSidebarStatus( )
    {
        if ( _platform.MacPreview || _platform.WindowsPreview )
        {
            return;
        }

        _hyprland?.Refresh( );
        _sidebarRead.Request( );
    }

    private void ShowSidebarReport( DoctorReport? report )
    {
        _sidebarReport = report;
        UpdateSidebarStatus( );
    }

    private void UpdateSidebarStatus( )
    {
        var lines = new List<string>( );
        var conflicts = Snapshot.Diagnostics.Count( issue => issue.Kind == BindingIssueKind.Collision );
        if ( conflicts > 0 )
        {
            lines.Add( _text.Structure.Conflicts( conflicts ) );
        }

        var taken = TakenKeyCount( );
        if ( taken > 0 )
        {
            lines.Add( _text.Structure.Taken( taken ) );
        }

        ShowSidebarStatus( ConfiguratorSections.Keybindings, string.Join( " · ", lines ) );
        if ( _sidebarReport is not { } report )
        {
            return;
        }

        var background = report.Background;
        var status = background.Daemon.Running ? _text.Structure.Running : "";
        if ( !background.Daemon.Running && background.Service.UnitFile == SetupFileState.NotInstalled )
        {
            status = _text.Structure.NotInstalled;
        }

        ShowSidebarStatus( ConfiguratorSections.Background, status );
        var warnings = DoctorSummary.Build( report, _text.Diagnostics.Report ).Issues.Length;
        ShowSidebarStatus( ConfiguratorSections.Diagnostics, warnings > 0 ? _text.Structure.Warnings( warnings ) : "" );
    }

    private void RefreshSidebarName( ListBoxItem item, string section, int count )
    {
        var name = _text.Editor.ChangedSection( _sidebar.AccessibleTitle( section ), count );
        if ( _sidebarStatuses.TryGetValue( section, out var block ) && block.IsVisible )
        {
            name += ", " + AutomationProperties.GetName( block );
        }

        AutomationProperties.SetName( item, name );
    }

    private int TakenKeyCount( )
    {
        if ( _hyprland is not null )
        {
            return HyprlandKeyConflicts.Find( _hyprland.Map, _session.Document.Config ).Count( key => !key.Yours );
        }

        return _sidebarReport?.HyprlandKeys.Keys.Count( key => !key.Yours ) ?? 0;
    }

    private void ShowSidebarStatus( string section, string text )
    {
        if ( _sidebarStatuses.TryGetValue( section, out var block ) )
        {
            ToolTip.SetTip( block, text );
            AutomationProperties.SetName( block, text );
            block.IsVisible = text.Length > 0;
            var item = _sections.Items.OfType<ListBoxItem>( ).FirstOrDefault( item => Equals( item.Tag, section ) );
            if ( item is not null )
            {
                RefreshSidebarName( item, section, _sidebar.ChangedCount( section ) );
            }
        }
    }
}

file static class LocalNames
{
    internal const double StatusDiameter = 6;

    internal const double StatusGap = 4;

    internal const string StatusPrefix = "sidebar_status_";
}
