using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Styling;
using Path = Avalonia.Controls.Shapes.Path;

namespace Tessera;

public sealed partial class TesseraKit
{
    /// <summary>A chevron pointing down, on the 16-unit icon grid; a collapsed group turns it to point at its title.</summary>
    private const string ChevronData = "M 4.5 6.5 L 8 10 L 11.5 6.5";

    /// <summary>A group title with its content, and a chevron at its end that only a collapsible group shows.</summary>
    private Grid HeadingTemplate( ListBoxItem heading, INameScope scope )
    {
        var presenter = Presenter( heading );
        var chevron = new Path
        {
            Name = PartNames.Chevron,
            Data = Geometry.Parse( ChevronData ),
            Width = Metrics.IconSize,
            Height = Metrics.IconSize,
            Margin = new Thickness( 0, 0, Metrics.Space( 2 ), 0 ),
            StrokeThickness = IconStroke,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            Stretch = Stretch.None,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };

        Grid.SetColumn( chevron, 1 );
        presenter.RegisterInNameScope( scope );
        chevron.RegisterInNameScope( scope );

        return new Grid
        {
            ColumnDefinitions = new ColumnDefinitions( "*,Auto" ),
            Background = Avalonia.Media.Brushes.Transparent,
            Children = { presenter, chevron }
        };
    }

    /// <summary>
    /// A heading that <see cref="NavigationGroups"/> made collapsible takes the pointer and shows its chevron, which brightens under
    /// the pointer and turns to point at the title while the group is collapsed.
    /// </summary>
    private void AddCollapsibleStyles( ControlTheme theme )
    {
        theme.Children.Add( ThemeStyles.Part( null, PartNames.Chevron, Visual.IsVisibleProperty, false ) );
        theme.Children.Add( ThemeStyles.Part( null, PartNames.Chevron, Shape.StrokeProperty, Brushes.TextFaint ) );
        theme.Children.Add( ThemeStyles.State( NavigationGroups.CollapsibleClass, InputElement.IsHitTestVisibleProperty, true ) );
        theme.Children.Add( ThemeStyles.State( NavigationGroups.CollapsibleClass, InputElement.CursorProperty, new Cursor( StandardCursorType.Hand ) ) );
        theme.Children.Add( ThemeStyles.Part( NavigationGroups.CollapsibleClass, PartNames.Chevron, Visual.IsVisibleProperty, true ) );
        theme.Children.Add( ThemeStyles.Part( States.PointerOver, PartNames.Chevron, Shape.StrokeProperty, Brushes.Text ) );
        theme.Children.Add( ThemeStyles.Part( NavigationGroups.CollapsedClass, PartNames.Chevron, Visual.RenderTransformProperty, Turned( ) ) );
    }

    /// <summary>A quarter turn against the clock, so the down chevron points at the title.</summary>
    private static TransformOperations Turned( )
    {
        var builder = TransformOperations.CreateBuilder( 1 );
        builder.AppendRotate( -Math.PI / 2 );

        return builder.Build( );
    }
}
