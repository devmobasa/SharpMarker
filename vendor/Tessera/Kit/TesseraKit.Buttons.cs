using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace Tessera;

public sealed partial class TesseraKit
{
    /// <summary>A button's colours at rest, under the pointer and pressed. A null border draws none.</summary>
    private sealed record ButtonLook(
        IBrush Background,
        IBrush Foreground,
        IBrush HoverBackground,
        IBrush HoverForeground,
        IBrush PressedBackground,
        IBrush? Border,
        IBrush? HoverBorder,
        bool SurfaceOnFocus );

    private ButtonLook PrimaryLook( ) => new( Brushes.Accent, Brushes.TextOnAccent, Brushes.AccentHover, Brushes.TextOnAccent, Brushes.AccentPressed,
        null, null, false );

    private ButtonLook SecondaryLook( ) => new( Brushes.Control, Brushes.Text, Brushes.ControlHover, Brushes.Text, Brushes.ControlPressed,
        Brushes.Border, Brushes.BorderStrong, false );

    private ButtonLook GhostLook( ) => new( Avalonia.Media.Brushes.Transparent, Brushes.TextMuted, Brushes.Hover, Brushes.Text, Brushes.Pressed,
        null, null, true );

    private ButtonLook DestructiveLook( ) => new( Brushes.DangerAction, Brushes.TextOnAccent, Brushes.DangerActionHover, Brushes.TextOnAccent,
        Brushes.DangerAction, null, null, false );

    private ControlTheme ButtonTheme( ButtonLook look )
    {
        var theme = new ControlTheme( typeof( Button ) );
        theme.Setters.Add( new Setter( TemplatedControl.TemplateProperty, new FuncControlTemplate<Button>( FaceTemplate ) ) );
        theme.Setters.Add( new Setter( TemplatedControl.BackgroundProperty, look.Background ) );
        theme.Setters.Add( new Setter( TemplatedControl.ForegroundProperty, look.Foreground ) );
        theme.Setters.Add( new Setter( TemplatedControl.BorderBrushProperty, look.Border ?? Avalonia.Media.Brushes.Transparent ) );
        theme.Setters.Add( new Setter( TemplatedControl.BorderThicknessProperty, new Thickness( look.Border is null ? 0 : Metrics.BorderWidth ) ) );
        theme.Setters.Add( new Setter( TemplatedControl.PaddingProperty, new Thickness( Metrics.Space( 3 ), 0 ) ) );
        theme.Setters.Add( new Setter( Layoutable.MinHeightProperty, Metrics.ControlHeight ) );
        AddControlBasics( theme, Type.BodyStrong, Metrics.ControlRadius );

        // Later states win: focus, then hover, then press, then disabled.
        if ( look.SurfaceOnFocus )
        {
            theme.Children.Add( ThemeStyles.State( States.FocusVisible, TemplatedControl.BackgroundProperty, look.HoverBackground ) );
            theme.Children.Add( ThemeStyles.State( States.FocusVisible, TemplatedControl.ForegroundProperty, look.HoverForeground ) );
        }

        theme.Children.Add( ThemeStyles.State( States.PointerOver, TemplatedControl.BackgroundProperty, look.HoverBackground ) );
        theme.Children.Add( ThemeStyles.State( States.PointerOver, TemplatedControl.ForegroundProperty, look.HoverForeground ) );
        if ( look.HoverBorder is not null )
        {
            theme.Children.Add( ThemeStyles.State( States.PointerOver, TemplatedControl.BorderBrushProperty, look.HoverBorder ) );
        }

        theme.Children.Add( ThemeStyles.State( States.Pressed, TemplatedControl.BackgroundProperty, look.PressedBackground ) );
        AddDisabledAndRing( theme );

        return theme;
    }

    private ControlTheme SegmentTheme( )
    {
        var theme = new ControlTheme( typeof( ToggleButton ) );
        theme.Setters.Add( new Setter( TemplatedControl.TemplateProperty, new FuncControlTemplate<ToggleButton>( FaceTemplate ) ) );
        theme.Setters.Add( new Setter( TemplatedControl.BackgroundProperty, Avalonia.Media.Brushes.Transparent ) );
        theme.Setters.Add( new Setter( TemplatedControl.ForegroundProperty, Brushes.TextMuted ) );
        theme.Setters.Add( new Setter( TemplatedControl.BorderBrushProperty, Avalonia.Media.Brushes.Transparent ) );
        theme.Setters.Add( new Setter( TemplatedControl.BorderThicknessProperty, new Thickness( Metrics.BorderWidth ) ) );
        theme.Setters.Add( new Setter( TemplatedControl.PaddingProperty, new Thickness( Metrics.Space( 2.5 ), 0 ) ) );
        theme.Setters.Add( new Setter( Layoutable.MinHeightProperty, Metrics.ControlHeight - 2 * SegmentInset ) );
        AddControlBasics( theme, Type.Body, Metrics.ControlRadius - SegmentInset );

        // Later states win: hover, then checked, then disabled.
        theme.Children.Add( ThemeStyles.State( States.PointerOver, TemplatedControl.ForegroundProperty, Brushes.Text ) );
        theme.Children.Add( ThemeStyles.State( States.Checked, TemplatedControl.BackgroundProperty, Brushes.Raised ) );
        theme.Children.Add( ThemeStyles.State( States.Checked, TemplatedControl.BorderBrushProperty, Brushes.Border ) );
        theme.Children.Add( ThemeStyles.State( States.Checked, TemplatedControl.ForegroundProperty, Brushes.Text ) );
        theme.Children.Add( ThemeStyles.State( States.Checked, TemplatedControl.FontWeightProperty, Type.BodyStrong.Weight ) );
        AddDisabledAndRing( theme );

        return theme;
    }

    /// <summary>The padding between a segmented control's track and its segments.</summary>
    internal const double SegmentInset = 2;

    /// <summary>What every pressable control shares: its type, radius, hand cursor and own focus ring instead of the adorner.</summary>
    private void AddControlBasics( ControlTheme theme, TextRole text, double radius )
    {
        theme.Setters.Add( new Setter( TemplatedControl.CornerRadiusProperty, new CornerRadius( radius ) ) );
        theme.Setters.Add( new Setter( TemplatedControl.FontSizeProperty, text.Size ) );
        theme.Setters.Add( new Setter( TemplatedControl.FontWeightProperty, text.Weight ) );
        theme.Setters.Add( new Setter( Control.FocusAdornerProperty, null ) );
        theme.Setters.Add( new Setter( Visual.ClipToBoundsProperty, false ) );
        theme.Setters.Add( new Setter( InputElement.CursorProperty, new Cursor( StandardCursorType.Hand ) ) );
        theme.Setters.Add( new Setter( ContentControl.HorizontalContentAlignmentProperty, HorizontalAlignment.Center ) );
        theme.Setters.Add( new Setter( ContentControl.VerticalContentAlignmentProperty, VerticalAlignment.Center ) );
    }

    private void AddDisabledAndRing( ControlTheme theme )
    {
        theme.Children.Add( ThemeStyles.State( States.Disabled, Visual.OpacityProperty, Metrics.DisabledOpacity ) );
        theme.Children.Add( ThemeStyles.State( States.Disabled, InputElement.CursorProperty, Cursor.Default ) );
        theme.Children.Add( ThemeStyles.Part( States.FocusVisible, PartNames.FocusRing, Border.BorderBrushProperty, Brushes.Focus ) );
    }

    /// <summary>
    /// A rounded face with the content, and the focus ring just outside it. The ring has no brush until the control has keyboard
    /// focus, so pointer clicks never show it; its brush is left to the theme's styles, never set locally here.
    /// </summary>
    private Panel FaceTemplate( ContentControl control, INameScope scope )
    {
        var presenter = Presenter( control );
        var face = new Border
        {
            Name = PartNames.Face,
            Child = presenter,
            [!Border.BackgroundProperty] = control[!TemplatedControl.BackgroundProperty],
            [!Border.BorderBrushProperty] = control[!TemplatedControl.BorderBrushProperty],
            [!Border.BorderThicknessProperty] = control[!TemplatedControl.BorderThicknessProperty],
            [!Border.CornerRadiusProperty] = control[!TemplatedControl.CornerRadiusProperty]
        };

        face.Transitions = ControlTransitions( Border.BackgroundProperty, Border.BorderBrushProperty );

        var ring = FocusRingPart( control.CornerRadius );
        presenter.RegisterInNameScope( scope );
        face.RegisterInNameScope( scope );
        ring.RegisterInNameScope( scope );

        return new Panel { Children = { face, ring } };
    }

    /// <summary>The template's focus ring around a face with <paramref name="radius"/>. It stays out of hit testing.</summary>
    private Border FocusRingPart( CornerRadius radius )
    {
        var outset = Metrics.FocusRingOutset;

        return new Border
        {
            Name = PartNames.FocusRing,
            Margin = new Thickness( -outset ),
            BorderThickness = new Thickness( Metrics.FocusRingWidth ),
            CornerRadius = new CornerRadius( radius.TopLeft + outset, radius.TopRight + outset, radius.BottomRight + outset, radius.BottomLeft + outset ),
            IsHitTestVisible = false
        };
    }

    /// <param name="padded">False when the template applies the control's padding around more than the content.</param>
    private static ContentPresenter Presenter( ContentControl control, bool padded = true )
    {
        var presenter = new ContentPresenter
        {
            Name = PartNames.ContentPresenter,
            [!ContentPresenter.ContentProperty] = control[!ContentControl.ContentProperty],
            [!ContentPresenter.ContentTemplateProperty] = control[!ContentControl.ContentTemplateProperty],
            [!ContentPresenter.HorizontalContentAlignmentProperty] = control[!ContentControl.HorizontalContentAlignmentProperty],
            [!ContentPresenter.VerticalContentAlignmentProperty] = control[!ContentControl.VerticalContentAlignmentProperty],
            [!ContentPresenter.ForegroundProperty] = control[!TemplatedControl.ForegroundProperty]
        };

        if ( padded )
        {
            presenter[!ContentPresenter.PaddingProperty] = control[!TemplatedControl.PaddingProperty];
        }

        return presenter;
    }

    /// <summary>Brush transitions over the motion token's control duration, or none when motion is reduced.</summary>
    private Transitions? ControlTransitions( params AvaloniaProperty[] properties )
    {
        if ( !Motion.Enabled )
        {
            return null;
        }

        var transitions = new Transitions( );
        foreach ( var property in properties )
        {
            transitions.Add( new BrushTransition { Property = property, Duration = Motion.Control, Easing = new Avalonia.Animation.Easings.CubicEaseOut( ) } );
        }

        return transitions;
    }
}
