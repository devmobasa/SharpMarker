using System.Collections.Immutable;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using Tessera;

namespace SharpMarker.Configurator;

public sealed partial class EditorWindow
{
    private const double HeaderMarginLeft = 20;

    private const double HeaderMarginTop = 6;

    private const double HeaderMarginRight = 12;

    private const double HeaderMarginBottom = 4;

    /// <summary>
    /// The sidebar and the page pane above; below the page, a notice when one is needed and the save bar, with About beside
    /// the save bar. Children are added in reading order, so Tab moves from the section list into the page, then to the
    /// notice, the save bar and About.
    /// </summary>
    private Grid Shell( ImmutableArray<SettingsSections.Group> groups )
    {
        var shell = new Grid { ColumnDefinitions = new ColumnDefinitions( "Auto,*" ), RowDefinitions = new RowDefinitions( "*,Auto,Auto" ) };
        var rail = new Border
        {
            Width = SettingsTheme.SidebarWidth,
            Background = CompanionTheme.Brushes.Sunken,
            BorderBrush = CompanionTheme.Brushes.BorderMuted,
            BorderThickness = new Thickness( 0, 0, 1, 0 )
        };

        Grid.SetRowSpan( rail, 3 );
        shell.Children.Add( rail );

        var sidebar = Sidebar( groups );
        Grid.SetRowSpan( sidebar, 3 );
        shell.Children.Add( sidebar );

        _page.Name = EditorNames.SettingsPage;
        _page.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        _page.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        var pane = PagePane( );
        Grid.SetColumn( pane, 1 );
        shell.Children.Add( pane );

        var notice = Saving.Bar.Notice( );
        Grid.SetColumn( notice, 1 );
        Grid.SetRow( notice, 1 );
        shell.Children.Add( notice );

        var footer = Saving.Bar.Footer( );
        Grid.SetColumn( footer, 1 );
        Grid.SetRow( footer, 2 );
        shell.Children.Add( footer );

        return shell;
    }

    private DockPanel Sidebar( ImmutableArray<SettingsSections.Group> groups )
    {
        var titles = new StackPanel { Spacing = 1, Margin = new Thickness( 1.5 * CompanionTheme.Unit, 0, 0, 0 ), VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add( CompanionTheme.Kit.Text( _text.Editor.Settings, CompanionTheme.Type.Title ) );
        titles.Children.Add( CompanionTheme.Kit.Text( BuildInfo.ProductName, CompanionTheme.Type.Description, TextTone.Muted ) );
        var header = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions( "Auto,*" ),
            Margin = new Thickness( HeaderMarginLeft, HeaderMarginTop, HeaderMarginRight, HeaderMarginBottom )
        };

        header.Children.Add( new Border { Width = 4 * CompanionTheme.Unit, Height = 4 * CompanionTheme.Unit, Child = new AppIcon( ) } );
        Grid.SetColumn( titles, 1 );
        header.Children.Add( titles );

        _sections.Name = EditorNames.SettingsSections;
        _sections.Background = Brushes.Transparent;
        _sections.BorderThickness = new Thickness( 0 );
        _sections.Padding = new Thickness( 1.5 * CompanionTheme.Unit, 0 );
        _sections.SelectionMode = SelectionMode.Single;
        AutomationProperties.SetName( _sections, _text.Editor.SettingsSections );
        _sidebar.Fill( groups, SectionWithStatus );

        var search = _search.SearchBox( );
        var sidebar = new DockPanel { Width = SettingsTheme.SidebarWidth };
        DockPanel.SetDock( header, Dock.Top );
        DockPanel.SetDock( search, Dock.Top );
        sidebar.Children.Add( header );
        sidebar.Children.Add( search );
        var changed = _changes.CreateButton( );
        DockPanel.SetDock( changed, Dock.Top );
        sidebar.Children.Add( changed );
        sidebar.Children.Add( SettingsSidebar.AboutButton( _text.Editor.About, ShowAbout ) );
        sidebar.Children.Add( new Panel { Children = { _sections, _search.Scopes } } );

        return sidebar;
    }

    private void DismissWhatsNew( )
    {
        _search.Clear( );
        ShowSection( UiLanguageNames.Section );
        _search.Focus( );
    }

    private void ShowSection( string section )
    {
        section = SettingsSections.PageOf( section );
        _sidebar.Reveal( SidebarItem( section ) );
        _section = section;
        _search.Go( new PaneEvent.SectionChosen( ) );

        ShowPage( );
    }

    /// <summary>Follows a Settings field link and spotlights its row.</summary>
    private void OpenSetting( string section, string key )
    {
        ShowSection( section );
        RevealSetting( section, key );
    }

    private ListBoxItem SidebarItem( string section ) => _sections
        .Items.OfType<ListBoxItem>( )
        .First( item => Equals( item.Tag, section ) );

    /// <summary>
    /// Shows this companion's About window as a dialog owned by Settings, or brings the open one forward. Unsaved edits stay
    /// in the document; About reads only the build snapshot.
    /// </summary>
    private void ShowAbout( )
    {
        if ( _about is not null )
        {
            _about.Activate( );

            return;
        }

        var about = new AboutWindow( BuildInfo.Parse( CompanionLaunch.OwnBuild ), _text ) { WindowStartupLocation = WindowStartupLocation.CenterOwner };
        about.Closed += ( _, _ ) => _about = null;
        _about = about;
        about.Show( this );
    }
}
