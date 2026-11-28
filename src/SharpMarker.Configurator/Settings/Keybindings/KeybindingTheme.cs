using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Tessera;
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator;

/// <summary>
/// The Keybindings page's own look in the About palette: keycap chips for shortcuts, small icon buttons, and the segmented
/// choice for the page's filters.
/// </summary>
internal static class KeybindingTheme
{
    internal const double ChipHeight = 28;

    internal const double IconButtonSize = 28;

    internal const double GlyphSize = 16;

    private const string KeyPlus = "+";

    internal static readonly Geometry PlusGeometry = Geometry.Parse( "M 8 3 L 8 13 M 3 8 L 13 8" );

    internal static readonly Geometry CloseGeometry = Geometry.Parse( "M 4.5 4.5 L 11.5 11.5 M 11.5 4.5 L 4.5 11.5" );

    internal static readonly Geometry ResetGeometry = Geometry.Parse( "M 3.25 8 A 4.75 4.75 0 1 0 4.64 4.64 M 3 2.25 L 3 5.25 L 6 5.25" );

    internal static readonly Geometry PencilGeometry = Geometry.Parse(
        "M 3 13 L 3.7 10.2 L 10.8 3.1 A 1 1 0 0 1 12.2 3.1 L 12.9 3.8 A 1 1 0 0 1 12.9 5.2 L 5.8 12.3 Z M 9.8 4.1 L 11.9 6.2" );

    internal static readonly Geometry KeyboardGeometry = Geometry.Parse(
        "M 2.75 4.5 L 13.25 4.5 A 1 1 0 0 1 14.25 5.5 L 14.25 11.5 A 1 1 0 0 1 13.25 12.5 L 2.75 12.5 A 1 1 0 0 1 1.75 11.5 " +
        "L 1.75 5.5 A 1 1 0 0 1 2.75 4.5 Z M 4.5 7.25 L 4.55 7.25 M 7 7.25 L 7.05 7.25 M 9.5 7.25 L 9.55 7.25 M 11.9 7.25 L 11.95 7.25 " +
        "M 5 10 L 11 10" );

    /// <summary>A square icon button with the glyph drawn in the button's own foreground, so it follows hover and disabled states.</summary>
    internal static Button IconButton( string name, string label, Geometry glyph, string? tip = null )
    {
        var path = Glyph( glyph, GlyphSize );
        var button = new Button { Name = name, Theme = CompanionTheme.Kit.GhostButton, Width = IconButtonSize, Height = IconButtonSize, Content = path };
        Bound( button, path );
        AutomationProperties.SetName( button, label );
        ToolTip.SetTip( button, tip ?? label );

        return button;
    }

    /// <summary>A stroked glyph on the 16-unit grid whose stroke follows the foreground of <paramref name="button"/>.</summary>
    internal static void Bound( Button button, Path glyph ) => glyph.Bind( Shape.StrokeProperty, button.GetObservable( TemplatedControl.ForegroundProperty ) );

    internal static Path Glyph( Geometry geometry, double size ) => new( )
    {
        Data = geometry,
        Width = size,
        Height = size,
        StrokeThickness = 1.5,
        StrokeLineCap = PenLineCap.Round,
        StrokeJoin = PenLineJoin.Round,
        Stretch = Stretch.None,
        IsHitTestVisible = false
    };

    /// <summary>A chord drawn as a keycap: each key in medium monospace, joined by plus signs.</summary>
    internal static StackPanel KeycapText( string display, IBrush? foreground = null, bool splitKeys = true )
    {
        var text = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        List<string> parts = splitKeys ? KeyParts( display ) : [display];
        for ( var index = 0; index < parts.Count; index++ )
        {
            if ( index > 0 )
            {
                text.Children.Add( KeycapLabel( KeyPlus, CompanionTheme.Brushes.TextFaint, FontWeight.Normal ) );
            }

            text.Children.Add( KeycapLabel( parts[index], foreground ?? CompanionTheme.Brushes.Text, CompanionTheme.Type.BodyStrong.Weight ) );
        }

        return text;
    }

    /// <summary>The keys of a chord in display form. A trailing plus is the plus key itself, as in <c>Ctrl++</c>.</summary>
    internal static List<string> KeyParts( string display )
    {
        if ( display == KeyPlus )
        {
            return [KeyPlus];
        }

        if ( !display.EndsWith( KeyPlus + KeyPlus, StringComparison.Ordinal ) )
        {
            return [.. display.Split( '+', StringSplitOptions.RemoveEmptyEntries )];
        }

        var modifiers = display[..^2].Split( '+', StringSplitOptions.RemoveEmptyEntries );

        return [.. modifiers, KeyPlus];
    }

    /// <summary>The raised pill behind a chip: a faint edge and a darker bottom edge, like the side of a key.</summary>
    internal static Border Keycap( Control content, bool accent = false ) => new( )
    {
        Height = ChipHeight,
        Background = CompanionTheme.Brushes.Raised,
        BorderBrush = accent ? CompanionTheme.Brushes.Accent : CompanionTheme.Brushes.BorderStrong,
        BorderThickness = new Thickness( 1, 1, 1, 2 ),
        CornerRadius = new CornerRadius( CompanionTheme.Metrics.ControlRadius ),
        Child = content
    };

    private static TextBlock KeycapLabel( string text, IBrush foreground, FontWeight weight ) => new( )
    {
        Text = text,
        FontFamily = CompanionTheme.Type.Monospace,
        FontSize = CompanionTheme.Type.Body.Size,
        FontWeight = weight,
        Foreground = foreground,
        VerticalAlignment = VerticalAlignment.Center
    };
}
