using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Tessera;

namespace SharpMarker.Configurator;

/// <summary>The places on a position picker's miniature screen.</summary>
internal static partial class SettingsTheme
{
    private const double SlotRadius = 5;

    /// <summary>
    /// A place on a miniature screen: a dim slot that brightens under the pointer and turns accent, with its check showing, when it
    /// is the chosen place. Keyboard focus draws the 2-pixel ring the rest of Settings uses.
    /// </summary>
    internal static readonly ControlTheme PositionSlot = PositionSlotTheme( Brushes.Transparent );

    internal static readonly ControlTheme PreviewChoice = PositionSlotTheme( CompanionTheme.Brushes.Text );

    private static ControlTheme PositionSlotTheme( IBrush foreground )
    {
        var theme = new ControlTheme( typeof( RadioButton ) );
        theme.Setters.Add( new Setter( TemplatedControl.TemplateProperty, new FuncControlTemplate<RadioButton>( PositionSlotTemplate ) ) );
        theme.Setters.Add( new Setter( TemplatedControl.BackgroundProperty, CompanionTheme.Brushes.Track ) );
        theme.Setters.Add( new Setter( TemplatedControl.ForegroundProperty, foreground ) );
        theme.Setters.Add( new Setter( TemplatedControl.CornerRadiusProperty, new CornerRadius( SlotRadius ) ) );
        theme.Setters.Add( new Setter( TemplatedControl.PaddingProperty, new Thickness( 0 ) ) );
        theme.Setters.Add( new Setter( Control.FocusAdornerProperty, null ) );
        theme.Setters.Add( new Setter( Visual.ClipToBoundsProperty, false ) );
        theme.Setters.Add( new Setter( InputElement.CursorProperty, new Cursor( StandardCursorType.Hand ) ) );
        theme.Setters.Add( new Setter( ContentControl.HorizontalContentAlignmentProperty, HorizontalAlignment.Center ) );
        theme.Setters.Add( new Setter( ContentControl.VerticalContentAlignmentProperty, VerticalAlignment.Center ) );

        // Later states win: hover, then the chosen place, then the chosen place under the pointer.
        theme.Children.Add( ThemeStyles.State( LocalNames.PointerOver, TemplatedControl.BackgroundProperty, CompanionTheme.Brushes.TrackHover ) );
        theme.Children.Add( ThemeStyles.State( LocalNames.Checked, TemplatedControl.BackgroundProperty, CompanionTheme.Brushes.Accent ) );
        theme.Children.Add( ThemeStyles.State( LocalNames.Checked, TemplatedControl.ForegroundProperty, CompanionTheme.Brushes.TextOnAccent ) );
        theme.Children.Add( ChosenUnderPointer( ) );
        var ring = ThemeStyles.Part( LocalNames.FocusVisible, ProtocolNames.PARTFocusRing, Border.BorderBrushProperty, CompanionTheme.Brushes.Focus );
        theme.Children.Add( ring );

        return theme;
    }

    private static Style ChosenUnderPointer( )
    {
        var style = new Style( selector => selector
            .Nesting( )
            .Class( LocalNames.Checked )
            .Class( LocalNames.PointerOver ) );

        style.Setters.Add( new Setter( TemplatedControl.BackgroundProperty, CompanionTheme.Brushes.AccentHover ) );

        return style;
    }

    /// <summary>The slot's face with its check, and the focus ring just outside it, which only keyboard focus colours.</summary>
    private static Panel PositionSlotTemplate( RadioButton slot, INameScope scope )
    {
        var presenter = Presenter( slot );
        var face = Face( slot, presenter );
        var ring = new Border
        {
            Name = ProtocolNames.PARTFocusRing,
            Margin = new Thickness( -CompanionTheme.Metrics.FocusRingOutset ),
            BorderThickness = new Thickness( CompanionTheme.Metrics.FocusRingWidth ),
            CornerRadius = new CornerRadius( SlotRadius + CompanionTheme.Metrics.FocusRingOutset ),
            IsHitTestVisible = false
        };

        presenter.RegisterInNameScope( scope );
        face.RegisterInNameScope( scope );
        ring.RegisterInNameScope( scope );

        return new Panel { Children = { face, ring } };
    }
}

file static class LocalNames
{
    internal const string Checked = ":checked";

    internal const string FocusVisible = ":focus-visible";

    internal const string PointerOver = ":pointerover";
}
