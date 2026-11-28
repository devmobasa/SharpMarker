using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

internal sealed partial class KeybindingsToolbar
{
    private const double ActionHeight = 28;

    private readonly TextBlock _question = new( );

    private readonly Button _resetShown;

    private readonly MenuItem _resetAll;

    private readonly Button _confirm;

    private readonly Button _cancel;

    private readonly WrapPanel _questionRow = new( ) { ItemSpacing = CompanionTheme.Unit, LineSpacing = CompanionTheme.Unit, IsVisible = false };

    private readonly WrapPanel _actionRow = new( ) { ItemSpacing = CompanionTheme.Unit, LineSpacing = CompanionTheme.Unit };

    internal Button CancelButton => _cancel;

    private WrapPanel Controls( )
    {
        var row = new WrapPanel { ItemSpacing = ToolbarSpacing, LineSpacing = CompanionTheme.Unit };
        row.Children.Add( Segments( ) );
        _resetShown.Click += ( _, _ ) => _callbacks.ResetRequested( false );
        _resetAll.Click += ( _, _ ) => _callbacks.ResetRequested( true );
        _confirm.Click += ( _, _ ) => _callbacks.ResetConfirmed( );
        _cancel.Click += ( _, _ ) => _callbacks.ResetCancelled( );
        _question.Name = KeybindingNames.ResetQuestion;
        _question.FontSize = CompanionTheme.Type.Body.Size;
        _question.TextWrapping = TextWrapping.Wrap;
        _question.VerticalAlignment = VerticalAlignment.Center;
        _question.MaxWidth = 25 * CompanionTheme.Unit;
        _actionRow.Children.Add( _resetShown );
        _actionRow.Children.Add( MoreMenu( ) );
        AddHyprlandActions( );
        _questionRow.Children.Add( _question );
        _questionRow.Children.Add( _confirm );
        _questionRow.Children.Add( _cancel );
        row.Children.Add( _actionRow );
        row.Children.Add( _questionRow );

        return row;
    }

    private Border Segments( )
    {
        var strip = new WrapPanel { ItemSpacing = 2, LineSpacing = 2 };
        foreach ( var (filter, label) in new[]
                 {
                     (KeybindingFilter.All, _text.Keybindings.All),
                     (KeybindingFilter.Modified, _text.Keybindings.Modified),
                     (KeybindingFilter.Conflicts, _text.Keybindings.Conflicts),
                     (KeybindingFilter.Unbound, _text.Keybindings.Unbound),
                     (KeybindingFilter.TakenByHyprland, _text.Keybindings.HyprlandFilter)
                 } )
        {
            strip.Children.Add( Segment( filter, label ) );
        }

        SelectSegment( );

        return CompanionTheme.Kit.SegmentTrack( strip );
    }

    private ToggleButton Segment( KeybindingFilter filter, string label )
    {
        var count = new TextBlock
        {
            FontSize = CompanionTheme.Type.Description.Size,
            Foreground = CompanionTheme.Brushes.TextFaint,
            VerticalAlignment = VerticalAlignment.Center
        };
        var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
        var segment = new ToggleButton
        {
            Name = KeybindingNames.Filter( filter ),
            Theme = CompanionTheme.Kit.Segment,
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { text, count } }
        };

        AutomationProperties.SetName( segment, label );
        segment.Click += ( _, _ ) => Chosen( filter );
        _segments[filter] = segment;
        _counts[filter] = count;
        _labels[filter] = label;

        return segment;
    }

    private void Chosen( KeybindingFilter filter )
    {
        Filter = filter;
        SelectSegment( );
        _callbacks.Changed( );
    }

    private void SelectSegment( )
    {
        foreach ( var (filter, segment) in _segments )
        {
            segment.IsChecked = filter == Filter;
        }

        ShowTakenSegment( );
    }

    /// <summary>Shows how many commands each filter lists.</summary>
    internal void SetCounts( Func<KeybindingFilter, int> count )
    {
        foreach ( var (filter, text) in _counts )
        {
            var number = count( filter );
            text.Text = number.ToString( System.Globalization.CultureInfo.InvariantCulture );
            text.Foreground = CountBrush( filter, number );
            AutomationProperties.SetName( _segments[filter], _text.Keybindings.FilterCount( _labels[filter], number ) );
        }

        var modified = count( KeybindingFilter.Modified );
        _changedStatus.Header = _text.Keybindings.ChangesFromDefaults( modified );
        _copyChanged.IsEnabled = modified > 0;
        _takenCount = count( KeybindingFilter.TakenByHyprland );
        ShowTakenSegment( );
    }

    /// <summary>Sets how many shortcuts "Reset shown" would reset and whether "Reset all keybindings" has anything to reset.</summary>
    internal void SetResets( int shown, int all )
    {
        _resetShown.Content = _text.Keybindings.ShownCount( shown );
        _resetShown.IsEnabled = shown > 0;
        _resetAll.IsEnabled = all > 0;
    }

    internal void Ask( string text )
    {
        _question.Text = text;
        _questionRow.IsVisible = true;
        _actionRow.IsVisible = false;
    }

    internal void Withdraw( )
    {
        _questionRow.IsVisible = false;
        _actionRow.IsVisible = true;
    }

    /// <summary>
    /// A compact chip that scrolls to <paramref name="category"/>. Its minimum height is lowered with its height, as the button theme's
    /// minimum would otherwise make it as tall as the filters.
    /// </summary>
    private void AddCategory( CommandCategoryId category )
    {
        var button = new Button
        {
            Name = KeybindingNames.Category( category ),
            Content = CategoryCaption( category ),
            Theme = CompanionTheme.Kit.SecondaryButton,
            Height = CompanionTheme.Metrics.CompactHeight,
            MinHeight = CompanionTheme.Metrics.CompactHeight,
            FontSize = CompanionTheme.Type.Description.Size,
            FontWeight = FontWeight.Normal,
            Padding = new Thickness( CompanionTheme.Metrics.Space( 2 ), 0 )
        };

        AutomationProperties.SetName( button, _text.Keybindings.GoTo( CategoryCaption( category ) ) );
        button.Click += ( _, _ ) => _callbacks.CategoryRequested( category );
        _categoryButtons[category] = button;
        _categories.Children.Add( button );
    }

    /// <summary>Shows a chip for each category that has a visible row.</summary>
    internal void ShowCategories( ISet<CommandCategoryId> visible )
    {
        foreach ( var (category, button) in _categoryButtons )
        {
            button.IsVisible = visible.Contains( category );
        }
    }

    private string CategoryCaption( CommandCategoryId category )
    {
        var id = CommandSpecifications.All.First( command => command.CategoryId == category ).Id;

        return _text.Commands.Entries[id].Category;
    }

    private static Button Action( string name, string text, ControlTheme theme ) => new( )
    {
        Name = name,
        Content = text,
        Theme = theme,
        Height = ActionHeight,
        FontSize = CompanionTheme.Type.Body.Size,
        Padding = new Thickness( 12, 0 )
    };
}
