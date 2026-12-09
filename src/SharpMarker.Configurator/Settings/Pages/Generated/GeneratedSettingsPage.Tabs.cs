using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// A long page split into tabs below its heading: a strip of tabs, each with how many of its settings are changed, and one panel per tab,
/// of which only the chosen one shows. Search, Changed settings and every other way to a setting open its tab first.
/// </summary>
internal sealed partial class GeneratedSettingsPage
{
    /// <summary>Each tab of the page, by its id.</summary>
    private readonly Dictionary<string, PageTab> _tabs = new( StringComparer.Ordinal );

    /// <summary>
    /// A control between the page's tabs and their cards that shows only on some of its tabs, as the Drawing page's preview shows on its ink
    /// and shapes tabs. It sits below the tabs, so the tabs stay where they are when it hides.
    /// </summary>
    private (Control View, string[] Tabs)? _tabCompanion;

    /// <summary>A tab's button, its changed-settings count and the panel holding its cards.</summary>
    private sealed record PageTab( ToggleButton Button, CountBadge Count, StackPanel Content );

    internal static string TabName( string section, string tab ) => StructureNames.TabPrefix + section + NameParts.Separator + tab;

    /// <summary>The control the window shows between the tabs and the cards on some of the tabs, added before the tabs so they go above it.</summary>
    private void AddAboveCards( )
    {
        if ( _host.AboveCards( Section ) is not { } companion )
        {
            return;
        }

        View.Children.Add( companion.View );
        _tabCompanion = companion;
    }

    /// <summary>
    /// Adds the section's tabs right below the page's heading when it has them, above anything already added such as a preview, and returns
    /// where each card goes: its tab's panel, or the page itself for a page shown whole.
    /// </summary>
    private Func<string, StackPanel> AddTabs( )
    {
        var tabs = SettingsCatalog.TabsOf( Section );
        if ( tabs.IsEmpty )
        {
            return _ => View;
        }

        // The tabs are one Tab stop, the chosen tab, as a position picker's places are; Left and Right move between them.
        var strip = new WrapPanel { Name = StructureNames.TabPrefix + Section, Orientation = Orientation.Horizontal };
        KeyboardNavigation.SetTabNavigation( strip, KeyboardNavigationMode.Once );
        View.Children.Insert( 1, strip );

        foreach ( var tab in tabs )
        {
            var content = new StackPanel { Spacing = View.Spacing };
            var (button, count) = TabButton( tab );
            strip.Children.Add( button );
            View.Children.Add( content );
            _tabs[tab] = new( button, count, content );
        }

        ChooseTab( _host.Memory.ChosenTabs.GetValueOrDefault( Section ) ?? tabs[0] );

        return group => _tabs[SettingsCatalog.TabOf( Section, group )!].Content;
    }

    private (ToggleButton Button, CountBadge Count) TabButton( string tab )
    {
        var title = Text.Structure.Tabs[tab];
        var count = new CountBadge( CountKind.Changed ) { Margin = new Thickness( TabLook.BadgeGap, 0, 0, 0 ) };
        var label = new StackPanel { Orientation = Orientation.Horizontal };
        label.Children.Add( new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center } );
        label.Children.Add( count );

        var button = new ToggleButton
        {
            Name = TabName( Section, tab ),
            Content = label,
            Theme = CompanionTheme.Kit.Segment,
            Padding = new Thickness( TabLook.SidePadding, TabLook.EndPadding ),
            Margin = new Thickness( 0, 0, CompanionTheme.Unit, CompanionTheme.Unit ),
            Tag = tab
        };

        SettingsLayout.Labelled( button, title );
        button.Click += ( _, _ ) => OpenTab( tab );
        button.KeyDown += ( _, args ) => OnTabKey( tab, args );

        return (button, count);
    }

    /// <summary>A tab chosen by the person: it shows from its top.</summary>
    private void OpenTab( string tab )
    {
        ChooseTab( tab );
        _host.Pane.UpdateLayout( );
        PageScroll.ScrollTo( _host.Pane, default );
    }

    /// <summary>
    /// Left and Right move between a page's tabs, as they move between the choices of a segmented setting. With Alt they are Back and
    /// Forward, which the window handles, so they never move between tabs.
    /// </summary>
    private void OnTabKey( string tab, KeyEventArgs args )
    {
        if ( args.KeyModifiers != KeyModifiers.None || args.Key is not (Key.Left or Key.Right) )
        {
            return;
        }

        var tabs = SettingsCatalog.TabsOf( Section );
        var step = args.Key == Key.Right ? 1 : -1;
        var next = tabs[(tabs.IndexOf( tab ) + step + tabs.Length) % tabs.Length];
        OpenTab( next );
        _tabs[next].Button.Focus( NavigationMethod.Directional );
        args.Handled = true;
    }

    /// <summary>
    /// Shows one tab of the page and hides the others; the page shows the same tab when it is built again. Tab enters the tabs at the chosen
    /// one and goes from it into the page.
    /// </summary>
    private void ChooseTab( string tab )
    {
        _host.Memory.ChosenTabs[Section] = tab;
        foreach ( var (candidate, view) in _tabs )
        {
            var chosen = candidate == tab;
            view.Button.IsChecked = chosen;
            view.Content.IsVisible = chosen;
            if ( chosen && view.Button.Parent is InputElement strip )
            {
                KeyboardNavigation.SetTabOnceActiveElement( strip, view.Button );
            }
        }

        if ( _tabCompanion is { } companion )
        {
            companion.View.IsVisible = companion.Tabs.Contains( tab );
        }

        foreach ( var image in _tabs[tab].Content.GetVisualDescendants( ).OfType<StylePreviewImage>( ) )
        {
            image.Request( );
        }
    }

    /// <summary>A card about to be revealed, or a row on it, shows its tab first, so it can be scrolled to and focused.</summary>
    internal void ShowTabOf( string group )
    {
        if ( SettingsCatalog.TabOf( Section, group ) is not { } tab || !_tabs.ContainsKey( tab ) || _host.Memory.ChosenTabs[Section] == tab )
        {
            return;
        }

        ChooseTab( tab );
        _host.Pane.UpdateLayout( );
    }

    /// <summary>Each tab counts its changed settings, as the sidebar counts a section's.</summary>
    private void RefreshTabCounts( SettingsChangeSummary changes )
    {
        foreach ( var (tab, view) in _tabs )
        {
            var count = changes.OnTab( Section, tab );
            view.Count.Show( count );
            SettingsLayout.Labelled( view.Button, Text.Editor.ChangedSection( Text.Structure.Tabs[tab], count ) );
        }
    }
}

/// <summary>Tabs a little more compact than buttons, so five of them and their counts share one row at the window's usual widths.</summary>
file static class TabLook
{
    internal const double SidePadding = 12;

    internal const double EndPadding = 4;

    internal const double BadgeGap = 6;
}
