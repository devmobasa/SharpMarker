using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace Tessera;

public sealed partial class TesseraKit
{
    private const string DecreaseButton = "PART_DecreaseButton";

    /// <summary>
    /// Gives <paramref name="window"/> the kit: its Fluent variant, page colour, interface font and body text, the Fluent resources
    /// and the styles for controls Fluent still draws. The window's content then picks the kit up from its resources and styles;
    /// a control that should look like one of the kit's themes still sets that theme, as <see cref="SecondaryButton"/>.
    /// Assumes Fluent is the application's base theme.
    /// </summary>
    public void Install( Window window )
    {
        ArgumentNullException.ThrowIfNull( window );

        window.RequestedThemeVariant = Tokens.Variant;
        window.Background = Brushes.Page;
        window.Foreground = Brushes.Text;
        window.FontFamily = Type.Family;
        window.FontSize = Type.Body.Size;
        ApplyFluentResources( window.Resources );

        foreach ( var style in CreateStyles( ) )
        {
            window.Styles.Add( style );
        }
    }

    /// <summary>
    /// New styles for the controls Fluent draws: a focus ring on choices, a spinner that keeps its field's corners and trimmed choice
    /// captions. Each call makes new styles, since a style belongs to one owner.
    /// </summary>
    public IReadOnlyList<IStyle> CreateStyles( ) =>
    [
        ChoiceRing( ),
        SpinnerEdge( ),
        ChoiceCaptions( )
    ];

    /// <summary>
    /// A ring of the kit's focus colour just outside a control with corners of <paramref name="radius"/>, for a control's
    /// <see cref="Control.FocusAdornerProperty"/>. The adorner layer clips adorners to their control by default, which would hide it.
    /// </summary>
    public FuncTemplate<Control> FocusRing( double radius ) => new( ( ) =>
    {
        var outset = Metrics.FocusRingOutset;
        var ring = new Border
        {
            Margin = new Thickness( -outset ),
            BorderThickness = new Thickness( Metrics.FocusRingWidth ),
            BorderBrush = Brushes.Focus,
            CornerRadius = new CornerRadius( radius + outset ),
            IsHitTestVisible = false
        };

        AdornerLayer.SetIsClipEnabled( ring, false );

        return ring;
    } );

    private Style ChoiceRing( )
    {
        var ring = new Style( selector => selector.OfType<ComboBox>( ) );
        ring.Setters.Add( new Setter( Control.FocusAdornerProperty, FocusRing( Metrics.ControlRadius ) ) );

        return ring;
    }

    /// <summary>The spinner's last button takes the field's rounded right corners, so it does not overrun the field's right border.</summary>
    private Style SpinnerEdge( )
    {
        var edge = new Style( selector => selector
            .OfType<ButtonSpinner>( )
            .Template( )
            .OfType<RepeatButton>( )
            .Name( DecreaseButton ) );

        var radius = Metrics.ControlRadius - Metrics.BorderWidth;
        var border = Metrics.BorderWidth;
        edge.Setters.Add( new Setter( TemplatedControl.CornerRadiusProperty, new CornerRadius( 0, radius, radius, 0 ) ) );
        edge.Setters.Add( new Setter( Layoutable.MarginProperty, new Thickness( 0, border, border, border ) ) );

        return edge;
    }

    private static Style ChoiceCaptions( )
    {
        var captions = new Style( selector => selector
            .OfType<ComboBox>( )
            .Descendant( )
            .OfType<TextBlock>( ) );

        captions.Setters.Add( new Setter( TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis ) );

        return captions;
    }
}
