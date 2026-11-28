using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Path = Avalonia.Controls.Shapes.Path;

namespace Tessera;

public sealed partial class TesseraKit
{
    /// <summary>The class <see cref="ShowKeyboardFocus"/> gives a list item that the keyboard focused.</summary>
    public const string KeyboardFocusClass = "keyboard";

    private const double IndicatorWidth = 3;

    private const double IconStroke = 1.5;

    /// <summary>Where a group's guide line runs, a little right of its heading's text.</summary>
    private double GuideOffset => Metrics.Space( 4 );

    /// <summary>Where a nested item's face starts, clear of the guide line.</summary>
    private double NestedIndent => Metrics.Space( 5.5 );

    /// <param name="nested">True for an item under a group heading: indented, on the group's guide line.</param>
    private ControlTheme NavigationItemTheme( bool nested )
    {
        var theme = new ControlTheme( typeof( ListBoxItem ) );
        var template = new FuncControlTemplate<ListBoxItem>( ( item, scope ) => NavigationItemTemplate( item, scope, nested ) );
        theme.Setters.Add( new Setter( TemplatedControl.TemplateProperty, template ) );
        theme.Setters.Add( new Setter( TemplatedControl.BackgroundProperty, Avalonia.Media.Brushes.Transparent ) );
        theme.Setters.Add( new Setter( TemplatedControl.ForegroundProperty, Brushes.TextMuted ) );
        theme.Setters.Add( new Setter( TemplatedControl.PaddingProperty, new Thickness( Metrics.Space( 3 ), 0 ) ) );
        theme.Setters.Add( new Setter( TemplatedControl.CornerRadiusProperty, new CornerRadius( Metrics.ControlRadius ) ) );
        theme.Setters.Add( new Setter( TemplatedControl.FontSizeProperty, Type.Body.Size ) );
        theme.Setters.Add( new Setter( TemplatedControl.FontWeightProperty, Type.Body.Weight ) );
        theme.Setters.Add( new Setter( Layoutable.HeightProperty, Metrics.ControlHeight ) );
        theme.Setters.Add( new Setter( Control.FocusAdornerProperty, null ) );
        theme.Setters.Add( new Setter( InputElement.CursorProperty, new Cursor( StandardCursorType.Hand ) ) );
        theme.Setters.Add( new Setter( ContentControl.HorizontalContentAlignmentProperty, HorizontalAlignment.Left ) );
        theme.Setters.Add( new Setter( ContentControl.VerticalContentAlignmentProperty, VerticalAlignment.Center ) );

        // Later states win: hover, then selection.
        theme.Children.Add( ThemeStyles.State( States.PointerOver, TemplatedControl.BackgroundProperty, Brushes.Hover ) );
        theme.Children.Add( ThemeStyles.State( States.PointerOver, TemplatedControl.ForegroundProperty, Brushes.Text ) );
        theme.Children.Add( ThemeStyles.State( States.Selected, TemplatedControl.BackgroundProperty, Brushes.Selected ) );
        theme.Children.Add( ThemeStyles.State( States.Selected, TemplatedControl.ForegroundProperty, Brushes.Text ) );
        theme.Children.Add( ThemeStyles.State( States.Selected, TemplatedControl.FontWeightProperty, Type.BodyStrong.Weight ) );
        theme.Children.Add( ThemeStyles.Part( null, PartNames.Indicator, Visual.IsVisibleProperty, false ) );
        theme.Children.Add( WithoutIcon( ) );
        theme.Children.Add( ThemeStyles.Part( States.Selected, PartNames.Indicator, Visual.IsVisibleProperty, true ) );
        theme.Children.Add( ThemeStyles.Part( States.FocusVisible, PartNames.FocusRing, Border.BorderBrushProperty, Brushes.Focus ) );
        var keyboard = new Style( selector => selector
            .Nesting( )
            .Class( KeyboardFocusClass )
            .Class( States.Focus )
            .Template( )
            .Name( PartNames.FocusRing ) );

        keyboard.Setters.Add( new Setter( Border.BorderBrushProperty, Brushes.Focus ) );
        theme.Children.Add( keyboard );

        return theme;
    }

    private ControlTheme NavigationHeadingTheme( )
    {
        var theme = new ControlTheme( typeof( ListBoxItem ) );
        theme.Setters.Add( new Setter( TemplatedControl.TemplateProperty, new FuncControlTemplate<ListBoxItem>( HeadingTemplate ) ) );

        theme.Setters.Add( new Setter( TemplatedControl.PaddingProperty, new Thickness( Metrics.Space( 3 ), 0, 0, 0 ) ) );
        theme.Setters.Add( new Setter( TemplatedControl.ForegroundProperty, Brushes.Text ) );
        theme.Setters.Add( new Setter( TemplatedControl.FontSizeProperty, Type.BodyStrong.Size ) );
        theme.Setters.Add( new Setter( TemplatedControl.FontWeightProperty, Type.BodyStrong.Weight ) );
        theme.Setters.Add( new Setter( Layoutable.HeightProperty, Type.BodyStrong.LineHeight ) );
        theme.Setters.Add( new Setter( Layoutable.MarginProperty, new Thickness( 0, Metrics.Space( 2 ), 0, 0 ) ) );
        theme.Setters.Add( new Setter( InputElement.FocusableProperty, false ) );
        theme.Setters.Add( new Setter( InputElement.IsHitTestVisibleProperty, false ) );
        theme.Setters.Add( new Setter( ContentControl.VerticalContentAlignmentProperty, VerticalAlignment.Center ) );
        theme.Setters.Add( new Setter( ContentControl.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch ) );
        AddCollapsibleStyles( theme );

        return theme;
    }

    /// <summary>
    /// The item's face with its content, an accent bar at its start that only selection shows, and the focus ring drawn just inside
    /// the face so the list's scroll viewer cannot clip it.
    /// </summary>
    private Panel NavigationItemTemplate( ListBoxItem item, INameScope scope, bool nested )
    {
        var indent = nested ? NestedIndent : 0;
        var presenter = Presenter( item, padded: false );
        var face = new Border
        {
            Name = PartNames.Face,
            Child = ItemContent( item, presenter, scope ),
            Margin = new Thickness( indent, 0, 0, 0 ),
            [!Border.BackgroundProperty] = item[!TemplatedControl.BackgroundProperty],
            [!Border.CornerRadiusProperty] = item[!TemplatedControl.CornerRadiusProperty]
        };

        face.Transitions = ControlTransitions( Border.BackgroundProperty );

        var indicator = new Border
        {
            Name = PartNames.Indicator,
            Width = IndicatorWidth,
            Height = Metrics.Space( 3.5 ),
            CornerRadius = new CornerRadius( IndicatorWidth / 2 ),
            Background = Brushes.Accent,
            Margin = new Thickness( IndicatorStart( nested ), 0, 0, 0 ),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };

        var ring = new Border
        {
            Name = PartNames.FocusRing,
            Margin = new Thickness( indent, 0, 0, 0 ),
            BorderThickness = new Thickness( Metrics.FocusRingWidth ),
            CornerRadius = new CornerRadius( Metrics.ControlRadius ),
            IsHitTestVisible = false
        };

        presenter.RegisterInNameScope( scope );
        face.RegisterInNameScope( scope );
        indicator.RegisterInNameScope( scope );
        ring.RegisterInNameScope( scope );

        var panel = new Panel { Children = { face, indicator, ring } };
        if ( nested )
        {
            var guide = Guide( );
            guide.RegisterInNameScope( scope );
            panel.Children.Insert( 0, guide );
        }

        return panel;
    }

    /// <summary>The item's icon, when <see cref="NavigationIcon"/> gives it one, before its content, both inside the item's padding.</summary>
    private Grid ItemContent( ListBoxItem item, ContentPresenter presenter, INameScope scope )
    {
        var icon = new Path
        {
            Name = PartNames.Icon,
            Width = Metrics.IconSize,
            Height = Metrics.IconSize,
            Margin = new Thickness( 0, 0, Metrics.Space( 2 ), 0 ),
            StrokeThickness = IconStroke,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            Stretch = Stretch.None,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            [!Path.DataProperty] = item[!NavigationIcon.GeometryProperty],
            [!Shape.StrokeProperty] = item[!TemplatedControl.ForegroundProperty]
        };

        icon.RegisterInNameScope( scope );
        Grid.SetColumn( presenter, 1 );

        return new Grid
        {
            ColumnDefinitions = new ColumnDefinitions( "Auto,*" ),
            Children = { icon, presenter },
            [!Layoutable.MarginProperty] = item[!TemplatedControl.PaddingProperty]
        };
    }

    /// <summary>Hides the icon part of an item without an icon, so its content starts at the padding.</summary>
    private static Style WithoutIcon( )
    {
        var style = new Style( selector => selector
            .Nesting( )
            .PropertyEquals( NavigationIcon.GeometryProperty, null )
            .Template( )
            .Name( PartNames.Icon ) );

        style.Setters.Add( new Setter( Visual.IsVisibleProperty, false ) );

        return style;
    }

    /// <summary>The group's guide line beside a nested item. Items stack without gaps, so their guides join into one line.</summary>
    private Border Guide( ) => new( )
    {
        Name = PartNames.Guide,
        Width = Metrics.BorderWidth,
        Margin = new Thickness( GuideOffset, 0, 0, 0 ),
        HorizontalAlignment = HorizontalAlignment.Left,
        Background = Brushes.BorderStrong,
        IsHitTestVisible = false
    };

    /// <summary>Where the selection marker starts: the item's edge, or centred on a nested item's guide line.</summary>
    private double IndicatorStart( bool nested )
    {
        if ( !nested )
        {
            return 0;
        }

        return GuideOffset - (IndicatorWidth - Metrics.BorderWidth) / 2;
    }

    /// <summary>
    /// Keeps the focus ring on an item of <paramref name="list"/> that the keyboard focused. Avalonia's list moves focus between
    /// its items without marking it as keyboard focus, so arrow keys would otherwise hide the ring; pointer presses never show it.
    /// </summary>
    public static void ShowKeyboardFocus( ListBox list )
    {
        ArgumentNullException.ThrowIfNull( list );

        var keyboard = false;
        list.AddHandler( InputElement.KeyDownEvent, ( _, _ ) => keyboard = true, RoutingStrategies.Tunnel, handledEventsToo: true );
        list.AddHandler( InputElement.PointerPressedEvent, ( _, _ ) => keyboard = false, RoutingStrategies.Tunnel, handledEventsToo: true );
        list.AddHandler( InputElement.GotFocusEvent, ( _, args ) =>
        {
            if ( args.Source is ListBoxItem item )
            {
                item.Classes.Set( KeyboardFocusClass, keyboard || args.NavigationMethod is NavigationMethod.Tab or NavigationMethod.Directional );
            }
        }, handledEventsToo: true );

        list.AddHandler( InputElement.LostFocusEvent, ( _, args ) =>
        {
            if ( args.Source is ListBoxItem item )
            {
                item.Classes.Remove( KeyboardFocusClass );
            }
        }, handledEventsToo: true );
    }
}
