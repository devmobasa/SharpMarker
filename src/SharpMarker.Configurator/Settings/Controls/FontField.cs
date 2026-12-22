using System.Collections.Immutable;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SharpMarker.Config;
using FontFamily = Avalonia.Media.FontFamily;

namespace SharpMarker.Configurator;

/// <summary>A font button and searchable popover. Unknown authored names stay available across machines.</summary>
internal sealed class FontField : StackPanel
{
    internal const string IssueSuffix = "_issue";

    internal const string FieldSuffix = "_field";

    private const double PopoverHeight = 280;

    private const double PopoverWidth = 320;

    private readonly ControlsText _text;

    private readonly SettingsStructureText _structure;

    private readonly string _label;

    private readonly Action<string> _change;

    private readonly TextBlock _issue = new( )
    {
        FontSize = CompanionTheme.Type.Description.Size,
        Foreground = CompanionTheme.Brushes.Warning.Foreground,
        TextWrapping = TextWrapping.Wrap
    };

    private readonly TextBox _search = new( );

    private readonly ListBox _list = new( ) { Height = PopoverHeight };

    private readonly Flyout _flyout = new( ) { Placement = PlacementMode.BottomEdgeAlignedRight };

    private FontCatalog _catalog = new( [] );

    private int _filter;

    private string _value = "";

    internal FontField( ControlsText text, string name, string label, Action<string> change, SettingsStructureText structure, bool allowDefault = false )
    {
        _text = text;
        _structure = structure;
        _change = change;
        _label = label;
        Name = name + FieldSuffix;
        Spacing = 4;
        Button = new Button { Name = name, Width = SettingsTheme.ControlWidth, Theme = CompanionTheme.Kit.SecondaryButton };
        AutomationProperties.SetName( Button, label );
        BuildPopover( name );
        if ( allowDefault )
        {
            AddDefaultChoice( name );
        }

        Button.Click += ( _, _ ) => _flyout.ShowAt( Button );
        _issue.Name = name + IssueSuffix;
        _issue.IsVisible = false;
        AutomationProperties.SetLiveSetting( _issue, AutomationLiveSetting.Polite );
        Children.Add( Button );
        Children.Add( _issue );
    }

    internal Button Button { get; }

    internal Flyout Popup => _flyout;

    internal string Value => _value;

    internal IReadOnlyList<string> Families => _catalog.Families.Select( family => family.Name ).ToArray( );

    internal string? IssueText => _issue.IsVisible ? _issue.Text : null;

    private void BuildPopover( string name )
    {
        _search.Name = name + LocalNames.SearchSuffix;
        _search.PlaceholderText = _structure.FindFont;
        AutomationProperties.SetName( _search, _structure.FindFont );
        _search.TextChanged += ( _, _ ) => Filter( );
        _search.AddHandler( KeyDownEvent, OnSearchKey, Avalonia.Interactivity.RoutingStrategies.Tunnel );
        _list.Name = name + LocalNames.ListSuffix;
        _list.ItemTemplate = new FuncDataTemplate<string>( ( family, _ ) => FontRow( family ) );
        _list.AddHandler( KeyDownEvent, OnListKey, Avalonia.Interactivity.RoutingStrategies.Tunnel );
        _list.PointerReleased += ( _, args ) =>
        {
            if ( args.InitialPressMouseButton == MouseButton.Left && args.Source is Control source &&
                source.GetVisualAncestors( ).OfType<ListBoxItem>( ).Any( ) )
            {
                Choose( );
            }
        };
        var filters = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        var captions = new[] { _structure.AllFonts, _structure.MonospaceFonts, _structure.ChineseFonts };
        for ( var index = 0; index < captions.Length; index++ )
        {
            var filter = index;
            var button = new RadioButton { Content = captions[index], GroupName = name, IsChecked = index == 0 };
            button.IsCheckedChanged += ( _, _ ) =>
            {
                if ( button.IsChecked == true )
                {
                    _filter = filter;
                    Filter( );
                }
            };

            filters.Children.Add( button );
        }

        _flyout.Content = new StackPanel { Width = PopoverWidth, Spacing = CompanionTheme.Unit, Children = { _search, filters, _list } };
        _flyout.Opened += ( _, _ ) =>
        {
            Filter( );
            _search.Focus( );
            Dispatcher.UIThread.Post( ( ) => _search.Focus( ), DispatcherPriority.Loaded );
        };

        _flyout.Closed += ( _, _ ) => Button.Focus( );
    }

    private void AddDefaultChoice( string name )
    {
        var button = new Button { Name = name + LocalNames.DefaultSuffix, Content = _text.None };
        button.Click += ( _, _ ) => Apply( "" );
        (( StackPanel ) _flyout.Content!).Children.Insert( 0, button );
    }

    private Control FontRow( string? family )
    {
        var check = new TextBlock { Text = string.Equals( family, _value, StringComparison.OrdinalIgnoreCase ) ? "✓" : "", Width = 20 };

        return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { check, Face( family ) } };
    }

    internal void Populate( FontCatalog catalog )
    {
        _catalog = catalog;
        Filter( );
    }

    internal void Show( string? value )
    {
        _value = value ?? "";
        Button.Content = _value.Length == 0 ? new TextBlock { Text = _text.None } : Face( _value );
        AutomationProperties.SetName( Button, _text.Named( _label, _value.Length == 0 ? _text.None : _value ) );
    }

    private void Filter( )
    {
        var names = MatchingFamilies( );
        _list.ItemsSource = names.Select( family => family.Name ).ToArray( );
        _list.SelectedItem = names.FirstOrDefault( family => family.Name.Equals( _value, StringComparison.OrdinalIgnoreCase ) )?.Name;
    }

    private ImmutableArray<SharpMarker.Config.FontFamily> MatchingFamilies( ) =>
        _catalog.Filter( _search.Text ?? "", _filter == LocalNames.Monospace, _filter == LocalNames.Chinese );

    private void OnSearchKey( object? sender, KeyEventArgs args )
    {
        if ( args.Key == Key.Down && _list.ItemCount > 0 )
        {
            _list.SelectedIndex = Math.Max( 0, _list.SelectedIndex );
            _list.ScrollIntoView( _list.SelectedItem! );
            _list.UpdateLayout( );
            _list.ContainerFromIndex( _list.SelectedIndex )?.Focus( NavigationMethod.Directional );
            args.Handled = true;
        }
        else if ( args.Key == Key.Enter )
        {
            ApplySearch( );
            args.Handled = true;
        }
        else if ( args.Key == Key.Escape )
        {
            _flyout.Hide( );
            args.Handled = true;
        }
    }

    private void ApplySearch( )
    {
        var names = MatchingFamilies( );
        var match = names.FirstOrDefault( family => Equals( family.Name, _list.SelectedItem ) ) ?? names.FirstOrDefault( );
        var family = match?.Name ?? _search.Text?.Trim( );
        if ( !string.IsNullOrWhiteSpace( family ) )
        {
            Apply( family );
        }
    }

    private void OnListKey( object? sender, KeyEventArgs args )
    {
        if ( args.Key is Key.Enter or Key.Space )
        {
            Choose( );
            args.Handled = true;
        }
        else if ( args.Key == Key.Escape )
        {
            _flyout.Hide( );
            args.Handled = true;
        }
        else if ( args.Key == Key.Up && _list.SelectedIndex <= 0 )
        {
            _search.Focus( );
            args.Handled = true;
        }
    }

    private void Choose( )
    {
        if ( _list.SelectedItem is string family )
        {
            Apply( family );
        }
    }

    private void Apply( string family )
    {
        Show( family );
        _change( family );
        _flyout.Hide( );
    }

    internal void ShowIssue( SettingsError? issue )
    {
        _issue.Text = issue switch
        {
            SettingsError.UnknownFont => _text.FontUnavailable,
            SettingsError.FontCatalogUnavailable => _text.FontCatalogUnavailable,
            _ => ""
        };

        _issue.IsVisible = _issue.Text.Length > 0;
    }

    internal static TextBlock Face( string? family ) => new( )
    {
        Text = family,
        FontFamily = family is { Length: > 0 } ? new FontFamily( family ) : FontFamily.Default,
        VerticalAlignment = VerticalAlignment.Center
    };
}

file static class LocalNames
{
    internal const string DefaultSuffix = "_default";

    internal const string SearchSuffix = "_search";

    internal const string ListSuffix = "_fonts";

    internal const int Monospace = 1;

    internal const int Chinese = 2;
}
