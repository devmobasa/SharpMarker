using System.Collections.Immutable;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using Tessera;
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator;

/// <summary>The window's sidebar: captions, counts and groups whose collapsed state lasts as long as the window.</summary>
internal sealed class SettingsSidebar
{
    private const string GroupPrefix = "group_";

    private const string SectionPrefix = "section_";

    private const double IconStroke = 1.5;

    private const double HeadingGap = 3;

    private const double AboutHeight = 28;

    private const double AboutMargin = 8;

    private readonly ListBox _list;

    private readonly Func<ConfiguratorText> _text;

    private readonly NavigationGroups _groups;

    private readonly Dictionary<string, GroupHeading> _headings = [];

    private readonly Dictionary<string, string> _names = [];

    private readonly Dictionary<string, CountBadge> _badges = [];

    private readonly Dictionary<string, int> _counts = [];

    internal SettingsSidebar( ListBox list, Func<ConfiguratorText> text )
    {
        _list = list;
        _text = text;

        _groups = new NavigationGroups( list );
        _groups.Toggled += ( _, key ) => RefreshHeading( key );
    }

    internal void Fill( ImmutableArray<SettingsSections.Group> groups, Func<string, string, Control> content )
    {
        _groups.Clear( );
        _headings.Clear( );
        _names.Clear( );
        _badges.Clear( );
        _list.Items.Clear( );

        foreach ( var group in groups )
        {
            var headed = group.Id != UiLanguageNames.Section;
            if ( headed )
            {
                AddHeading( group, _list.Items.Count == 0 );
            }

            foreach ( var section in group.Sections )
            {
                AddSection( group, section, headed, content );
            }
        }

        // All members must be present before Attach applies the retained collapsed state.
        foreach ( var (key, heading) in _headings )
        {
            _groups.Attach( heading.Item, key );
            RefreshHeading( key );
        }
    }

    /// <summary>The About button sits below the section list and follows it in the Tab order.</summary>
    internal static Button AboutButton( string title, Action show )
    {
        var about = new Button
        {
            Name = EditorNames.About,
            Content = title,
            Theme = CompanionTheme.Kit.SecondaryButton,
            Height = AboutHeight,
            Margin = new Thickness( AboutMargin ),
            FontSize = CompanionTheme.Type.Body.Size
        };
        AutomationProperties.SetName( about, title );
        about.Click += ( _, _ ) => show( );
        KeyboardNavigation.SetTabIndex( about, 1 );
        DockPanel.SetDock( about, Dock.Bottom );

        return about;
    }

    private void AddSection( SettingsSections.Group group, string section, bool headed, Func<string, string, Control> content )
    {
        var text = _text( );
        var caption = SettingsCatalog.Title( section, text );
        var name = caption;
        if ( headed && section == group.Id )
        {
            caption = text.Editor.General;
            name = text.Editor.GroupSection( text.Settings.GroupEntries[group.Id], caption );
        }

        _names[section] = name;
        var item = new ListBoxItem
        {
            Name = SectionPrefix + section,
            Content = caption,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            ContentTemplate = new FuncDataTemplate<string>( ( title, _ ) => content( section, title ?? "" ) ),
            Tag = section,
            Theme = headed ? CompanionTheme.Kit.NestedNavigationItem : CompanionTheme.Kit.NavigationItem
        };

        NavigationIcon.SetGeometry( item, SectionIcons.For( section ) );

        _list.Items.Add( item );
    }

    private void AddHeading( SettingsSections.Group group, bool first )
    {
        var title = _text( ).Settings.GroupEntries[group.Id];
        var row = CountedTitle( title, 0 );

        var heading = new ListBoxItem
        {
            Name = GroupPrefix + group.Id,
            Theme = CompanionTheme.Kit.NavigationHeading,
            Content = row,
            Margin = new Thickness( 0, first ? 0 : HeadingGap, 0, 0 )
        };

        AutomationProperties.SetName( heading, title );
        _headings[group.Id] = new GroupHeading( group, heading, ( CountBadge ) row.Children[1] );

        _list.Items.Add( heading );
    }

    private void RefreshHeading( string key )
    {
        var heading = _headings[key];
        var collapsed = _groups.IsCollapsed( key );
        var count = 0;
        if ( collapsed )
        {
            count = heading.Group.Sections.Sum( section => _counts.GetValueOrDefault( section ) );
        }

        heading.Badge.Show( count );
        var text = _text( );
        var title = text.Settings.GroupEntries[key];
        var help = collapsed ? text.Editor.GroupCollapsed( title ) : text.Editor.GroupExpanded( title );
        AutomationProperties.SetHelpText( heading.Item, help );
    }

    internal string AccessibleTitle( string section ) => _names[section];

    internal int ChangedCount( string section ) => _counts.GetValueOrDefault( section );

    internal void Reveal( ListBoxItem? item ) => _groups.Reveal( item );

    internal void Refresh( SettingsChangeSummary changes, Action<ListBoxItem, string, int> refreshName )
    {
        foreach ( var item in _list.Items.OfType<ListBoxItem>( ) )
        {
            if ( item.Tag is not string section )
            {
                continue;
            }

            var count = changes.InSection( section );
            _counts[section] = count;
            if ( _badges.TryGetValue( section, out var badge ) )
            {
                badge.Show( count );
            }

            refreshName( item, section, count );
        }

        foreach ( var key in _headings.Keys )
        {
            RefreshHeading( key );
        }
    }

    internal Grid CountedSection( string section, string title )
    {
        var row = CountedTitle( title, ChangedCount( section ) );
        _badges[section] = ( CountBadge ) row.Children[1];

        return row;
    }

    /// <summary>Changed uses the same icon grid, gap and foreground as Tessera's navigation items.</summary>
    internal Control ChangedContent( Button button, int count )
    {
        var icon = new Path
        {
            Data = SectionIcons.Changed,
            Width = CompanionTheme.Metrics.IconSize,
            Height = CompanionTheme.Metrics.IconSize,
            Margin = new Thickness( 0, 0, CompanionTheme.Metrics.Space( 2 ), 0 ),
            StrokeThickness = IconStroke,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            Stretch = Stretch.None,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            [!Path.StrokeProperty] = button[!TemplatedControl.ForegroundProperty]
        };

        var title = CountedTitle( _text( ).Editor.Changed, count );
        Grid.SetColumn( title, 1 );

        return new Grid { ColumnDefinitions = new ColumnDefinitions( "Auto,*" ), Children = { icon, title } };
    }

    /// <summary>A title with an amber count at its end; a count of zero is hidden.</summary>
    private static Grid CountedTitle( string title, int count )
    {
        var caption = new TextBlock
        {
            Text = title,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };

        var badge = new CountBadge( CountKind.Changed );
        badge.Show( count );
        Grid.SetColumn( badge, 1 );

        return new Grid { ColumnDefinitions = new ColumnDefinitions( "*,Auto" ), Children = { caption, badge } };
    }

    private sealed record GroupHeading( SettingsSections.Group Group, ListBoxItem Item, CountBadge Badge );
}
