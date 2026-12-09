using System.Collections.Immutable;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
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

    private const double AboutHeight = 28;

    private const double AboutMargin = 8;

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

        var notice = Notice( );
        Grid.SetColumn( notice, 1 );
        Grid.SetRow( notice, 1 );
        shell.Children.Add( notice );

        var footer = Footer( );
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
        var changed = ChangedButton( );
        DockPanel.SetDock( changed, Dock.Top );
        sidebar.Children.Add( changed );
        sidebar.Children.Add( AboutButton( ) );
        sidebar.Children.Add( new Panel { Children = { _sections, _search.Scopes } } );

        return sidebar;
    }

    /// <summary>
    /// About is information, not a settings action, so it is a compact button under the section list. It comes after the sections in the
    /// Tab order, as it did when it sat level with the save bar.
    /// </summary>
    private Button AboutButton( )
    {
        var about = new Button
        {
            Name = EditorNames.About,
            Content = _text.Editor.About,
            Theme = CompanionTheme.Kit.SecondaryButton,
            Height = AboutHeight,
            Margin = new Thickness( AboutMargin ),
            FontSize = CompanionTheme.Type.Body.Size
        };

        AutomationProperties.SetName( about, _text.Editor.About );
        about.Click += ( _, _ ) => ShowAbout( );
        KeyboardNavigation.SetTabIndex( about, 1 );
        DockPanel.SetDock( about, Dock.Bottom );

        return about;
    }

    private void ShowSection( string section )
    {
        section = SettingsSections.PageOf( section );
        _sidebar.Reveal( SidebarItem( section ) );
        _section = section;
        _search.Go( new PaneEvent.SectionChosen( ) );

        ShowPage( );
    }

    /// <summary>A tool's Edit drags link on the Keybindings page: the section of the drags that pick the tool, with that setting revealed.</summary>
    private void RevealDragSetting( string section, string key )
    {
        ShowSection( section );
        RevealSetting( section, key );
    }

    private ListBoxItem SidebarItem( string section ) => _sections
        .Items.OfType<ListBoxItem>( )
        .First( item => Equals( item.Tag, section ) );

    /// <summary>
    /// Closing with unsaved edits, a save conflict or a broken file shows a notice above the save bar, with its own choices.
    /// The choices, and each group of them, wrap onto further right-aligned lines when one line would run past the window.
    /// </summary>
    private Border Notice( )
    {
        _notice.Background = CompanionTheme.Brushes.Warning.Fill;
        _notice.CornerRadius = new CornerRadius( CompanionTheme.Metrics.CardRadius );
        _notice.Padding = new Thickness( 2 * CompanionTheme.Unit, 1.5 * CompanionTheme.Unit );
        _noticeText.Name = EditorNames.SaveNotice;
        _noticeText.TextWrapping = TextWrapping.Wrap;
        _noticeText.VerticalAlignment = VerticalAlignment.Center;
        var choices = new WrapPanel
        {
            ItemSpacing = CompanionTheme.Unit,
            LineSpacing = CompanionTheme.Unit,
            ItemsAlignment = WrapPanelItemsAlignment.End,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _closing, _conflict, _stylesConflict, _broken, _stylesBroken }
        };

        _broken.Theme = CompanionTheme.Kit.SecondaryButton;
        _broken.Height = 4 * CompanionTheme.Unit;
        _stylesBroken.Theme = CompanionTheme.Kit.SecondaryButton;
        _stylesBroken.Height = 4 * CompanionTheme.Unit;
        _notice.Child = new AdaptiveRow( _noticeText, choices ) { MinStartWidth = 20 * CompanionTheme.Unit, StackedAlignment = HorizontalAlignment.Right };

        _noticeRow.Background = CompanionTheme.Brushes.Page;
        _noticeRow.BorderBrush = CompanionTheme.Brushes.BorderMuted;
        _noticeRow.BorderThickness = new Thickness( 0, 1, 0, 0 );
        _noticeRow.Padding = new Thickness( 4 * CompanionTheme.Unit, 1.5 * CompanionTheme.Unit, 3 * CompanionTheme.Unit, 0 );
        _noticeRow.IsVisible = false;
        _noticeRow.Child = _notice;

        return _noticeRow;
    }

    /// <summary>
    /// The save bar: whether edits are saved, the settings file, and the actions. Save and Discard appear only with unsaved
    /// edits, Save the one primary action; Reload only without them, as a quiet button, since nothing then waits to be done.
    /// </summary>
    private Border Footer( )
    {
        var actionHeight = 4.5 * CompanionTheme.Unit;
        _revert = new ConfirmAction( _text.Controls, EditorNames.Discard, _text.Editor.Discard, _text.Editor.Revert, actionHeight,
            async ( ) => await ReadAgainAsync( SaveScope.Both, discard: true ), destructive: true, askWhen: ( ) => IsColourPage );
        _revert.Question = _text.Editor.RevertAllQuestion;

        ToolTip.SetTip( _reload, _text.Editor.ReloadHelp );
        _reload.Theme = CompanionTheme.Kit.GhostButton;
        _save.Theme = CompanionTheme.Kit.PrimaryButton;
        _reload.Height = actionHeight;
        _save.Height = actionHeight;

        var actions = new WrapPanel
        {
            ItemSpacing = CompanionTheme.Unit,
            LineSpacing = CompanionTheme.Unit,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                ResetAll( ).View,
                _reload,
                _revert.Trigger,
                _save
            }
        };

        var bar = new AdaptiveRow( SaveState( ), actions ) { MinStartWidth = 22 * CompanionTheme.Unit, StackedAlignment = HorizontalAlignment.Right };

        // With the top hairline, the padding leaves equal space above and below, so the bar's buttons line up with About.
        _bar.Background = CompanionTheme.Brushes.Page;
        _bar.BorderBrush = CompanionTheme.Brushes.BorderMuted;
        _bar.BorderThickness = new Thickness( 0, 1, 0, 0 );
        _bar.Padding = new Thickness( 4 * CompanionTheme.Unit, 1.75 * CompanionTheme.Unit, 3 * CompanionTheme.Unit, 1.75 * CompanionTheme.Unit + 1 );
        _bar.Child = new StackPanel { Spacing = CompanionTheme.Unit, Children = { _revert.Prompt, bar } };

        return _bar;
    }

    private StackPanel SaveState( )
    {
        var state = new StackPanel { Orientation = Orientation.Horizontal, Spacing = CompanionTheme.Unit, Children = { _dot, _state } };
        AutomationProperties.SetLiveSetting( _state, AutomationLiveSetting.Polite );
        AutomationProperties.SetLiveSetting( _status, AutomationLiveSetting.Polite );

        var path = new TextBlock
        {
            Name = EditorNames.ConfigPath,
            Text = _session.Document.WritePath,
            FontSize = CompanionTheme.Type.Description.Size,
            Foreground = CompanionTheme.Brushes.TextFaint,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };

        ToolTip.SetTip( path, _session.Document.WritePath );
        _copyPath.Prepare( _text.Editor );

        // A left-aligned grid sizes its star column to the path, so the copy button follows it and a long path is trimmed.
        var file = new Grid { ColumnDefinitions = new ColumnDefinitions( "*,Auto" ), HorizontalAlignment = HorizontalAlignment.Left };
        file.Children.Add( path );
        Grid.SetColumn( _copyPath.View, 1 );
        file.Children.Add( _copyPath.View );

        return new StackPanel { Spacing = 2, Children = { state, _status, file } };
    }

    private static Button Action( string label ) => new( ) { Content = label, Theme = CompanionTheme.Kit.SecondaryButton, Height = 4.5 * CompanionTheme.Unit };

    private async Task CopyPathAsync( )
    {
        if ( await _copyPath.CopyAsync( ( ) => Clipboard, _session.Document.WritePath, ( ) => _text ) )
        {
            DispatcherTimer.RunOnce( ( ) => _copyPath.ShowCopyGlyph( _text.Editor ), CopyPathButton.CopiedTime );
        }

        RefreshStatus( );
    }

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

    private Button AddCloseButton( string name, string label, Func<Task> action )
    {
        var button = Action( label );
        button.Name = name;
        button.Height = 4 * CompanionTheme.Unit;
        button.Click += async ( _, _ ) => await action( );
        _closing.Children.Add( button );

        return button;
    }
}
