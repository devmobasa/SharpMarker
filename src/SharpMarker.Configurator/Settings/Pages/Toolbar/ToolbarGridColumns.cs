using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using SharpMarker.Config;
using Tessera;

namespace SharpMarker.Configurator;

/// <summary>
/// The columns the two toolbar grids share: a label column and one fixed-width column for each layout, so the header, the setting rows and
/// the item rows line up. It builds the header, the rows and their cells, and it tints the column of the configured layout: the header
/// says "current" in the accent colour, and every cell of that column has a faint accent fill. A grid owns one instance.
/// </summary>
internal sealed class ToolbarGridColumns
{
    internal const double CellWidth = 76;

    private const double RowMinHeight = 40;

    private const double HeaderMinHeight = 48;

    private const double LabelPadding = 6;

    private const double LabelGap = 6;

    private static double HeaderFontSize => CompanionTheme.Type.Body.Size;

    private static double CaptionFontSize => CompanionTheme.Type.Caption.Size;

    private const double CurrentTintOpacity = 0.1;

    private static readonly IBrush CurrentTint = new ImmutableSolidColorBrush( ColorMath.WithAlpha( CompanionTheme.Kit.Palette.Accent, CurrentTintOpacity ) );

    private readonly string _prefix;

    private readonly ConfiguratorText _text;

    private readonly Dictionary<ToolbarLayout, HeaderCell> _headers = [];

    private readonly List<(ToolbarLayout Layout, Border Cell)> _cells = [];

    private readonly QuietUpdate _quiet = new( );

    /// <param name="prefix">Starts the names of the header and of everything the grid names.</param>
    internal ToolbarGridColumns( string prefix, ConfiguratorText text )
    {
        _prefix = prefix;
        _text = text;
    }

    /// <summary>The row of layout names above the grid: an empty label column, then Simple, Regular and Advanced.</summary>
    internal Border Header( )
    {
        var grid = Columns( );
        var index = 1;
        foreach ( var layout in ToolbarConfig.GridLayouts )
        {
            var header = new HeaderCell( _prefix, layout, _text );
            _headers[layout] = header;
            Grid.SetColumn( header.Cell, index++ );
            grid.Children.Add( header.Cell );
        }

        return new Border { Padding = new Thickness( 2 * CompanionTheme.Unit, 0 ), MinHeight = HeaderMinHeight, Child = grid };
    }

    /// <summary>One row: the label at the start of the label column, and each layout's content, or none, in its column.</summary>
    internal Border Row( Control label, Func<ToolbarLayout, Control?> content )
    {
        var grid = Columns( );
        label.VerticalAlignment = VerticalAlignment.Center;
        label.Margin = new Thickness( label.Margin.Left, LabelGap, 0, LabelGap );
        grid.Children.Add( label );
        var index = 1;
        foreach ( var layout in ToolbarConfig.GridLayouts )
        {
            var cell = new Border { Child = content( layout ) };
            _cells.Add( (layout, cell) );
            Grid.SetColumn( cell, index++ );
            grid.Children.Add( cell );
        }

        return new Border
        {
            Padding = new Thickness( 2 * CompanionTheme.Unit, 0 ),
            BorderBrush = CompanionTheme.Brushes.BorderMuted,
            MinHeight = RowMinHeight,
            Child = grid
        };
    }

    /// <summary>Forgets the cells of the rows built so far, before a grid builds its rows again.</summary>
    internal void Clear( ) => _cells.Clear( );

    /// <summary>Runs <paramref name="fill" /> with the cells' own change handlers silent, then marks <paramref name="current" />'s column.</summary>
    internal void Show( ToolbarLayout current, Action fill )
    {
        _quiet.Run( fill );

        foreach ( var (layout, header) in _headers )
        {
            header.Show( layout == current );
        }

        foreach ( var (layout, cell) in _cells )
        {
            cell.Background = layout == current ? CurrentTint : null;
        }
    }

    /// <summary>A plain check box that reports a change the person makes, but not one made while the grid is brought up to date.</summary>
    internal CheckBox Box( string name, string automationName, Action<bool> changed )
    {
        var check = new CheckBox { Name = name, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName( check, automationName );
        check.PropertyChanged += ( _, args ) =>
        {
            if ( args.Property == ToggleButton.IsCheckedProperty && !_quiet.IsRunning )
            {
                changed( check.IsChecked == true );
            }
        };

        return check;
    }

    /// <summary>The mark in a cell whose layout has no such item: muted, not focusable and not clickable.</summary>
    internal TextBlock Absent( string name, string automationName )
    {
        var mark = new TextBlock
        {
            Name = name,
            Text = _text.ToolbarLayouts.Absent,
            Foreground = CompanionTheme.Brushes.TextFaint,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Focusable = false,
            IsHitTestVisible = false
        };

        AutomationProperties.SetName( mark, automationName );

        return mark;
    }

    /// <summary>
    /// A row's name as a button: it turns the whole row on or off, and says so in its tooltip. It shows the hover and keyboard-focus
    /// surface of the window's icon buttons, so it reads as something to press.
    /// </summary>
    internal static Button RowLabel( string name, string text, string automationName, Action toggle )
    {
        var button = new Button
        {
            Name = name,
            Theme = CompanionTheme.Kit.GhostButton,
            HorizontalAlignment = HorizontalAlignment.Left,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness( LabelPadding, 3 ),
            Margin = new Thickness( -LabelPadding, 0, 0, 0 ),
            Content = new TextBlock
            {
                Text = text,
                FontSize = CompanionTheme.Type.Body.Size,
                FontWeight = FontWeight.Normal,
                Foreground = CompanionTheme.Brushes.Text,
                TextWrapping = TextWrapping.Wrap
            }
        };

        AutomationProperties.SetName( button, automationName );
        button.Click += ( _, _ ) => toggle( );

        return button;
    }

    /// <summary>Words the row label's tooltip for what its press does now: off when every layout has the row on, on otherwise.</summary>
    internal void ShowToggle( Button label, bool onEverywhere ) =>
        ToolTip.SetTip( label, onEverywhere ? _text.ToolbarLayouts.TurnOff : _text.ToolbarLayouts.TurnOn );

    private static Grid Columns( )
    {
        var grid = new Grid( );
        grid.ColumnDefinitions.Add( new ColumnDefinition( 1, GridUnitType.Star ) );
        foreach ( var _ in ToolbarConfig.GridLayouts )
        {
            grid.ColumnDefinitions.Add( new ColumnDefinition( CellWidth, GridUnitType.Pixel ) );
        }

        return grid;
    }

    /// <summary>The header of one layout's column: its name and, in the configured layout's column, the word "current".</summary>
    private sealed class HeaderCell
    {
        private readonly TextBlock _title;

        private readonly TextBlock _current;

        internal HeaderCell( string prefix, ToolbarLayout layout, ConfiguratorText text )
        {
            _title = new TextBlock
            {
                Text = text.ConfigurationChoices.ToolbarLayouts[layout],
                FontSize = HeaderFontSize,
                FontWeight = CompanionTheme.Type.BodyStrong.Weight,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            _current = new TextBlock
            {
                Name = ToolbarNames.Current( prefix, layout ),
                Text = text.ToolbarLayouts.Current,
                FontSize = CaptionFontSize,
                Foreground = CompanionTheme.Brushes.TextAccent,
                HorizontalAlignment = HorizontalAlignment.Center,
                IsVisible = false
            };

            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            stack.Children.Add( _title );
            stack.Children.Add( _current );
            Cell = new Border { Name = ToolbarNames.Header( prefix, layout ), Child = stack };
            AutomationProperties.SetName( Cell, text.ConfigurationChoices.ToolbarLayouts[layout] );
        }

        internal Border Cell { get; }

        internal void Show( bool current )
        {
            Cell.Background = current ? CurrentTint : null;
            _title.Foreground = current ? CompanionTheme.Brushes.TextAccent : CompanionTheme.Brushes.TextMuted;
            _current.IsVisible = current;
        }
    }
}
