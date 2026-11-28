using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Styling;

namespace Tessera;

public sealed partial class TesseraKit
{
    private const string KnobShadow = "0 1 2 0 #40000000";

    private ControlTheme SwitchTheme( )
    {
        var theme = new ControlTheme( typeof( CheckBox ) );
        theme.Setters.Add( new Setter( TemplatedControl.TemplateProperty, new FuncControlTemplate<CheckBox>( SwitchTemplate ) ) );
        theme.Setters.Add( new Setter( TemplatedControl.BackgroundProperty, Brushes.Track ) );
        theme.Setters.Add( new Setter( TemplatedControl.ForegroundProperty, Brushes.Knob ) );
        theme.Setters.Add( new Setter( Layoutable.WidthProperty, Metrics.SwitchWidth ) );
        theme.Setters.Add( new Setter( Layoutable.HeightProperty, Metrics.SwitchHeight ) );
        theme.Setters.Add( new Setter( Control.FocusAdornerProperty, null ) );
        theme.Setters.Add( new Setter( Visual.ClipToBoundsProperty, false ) );
        theme.Setters.Add( new Setter( InputElement.CursorProperty, new Cursor( StandardCursorType.Hand ) ) );

        // Later states win: hover, then checked, then checked with hover, then disabled.
        theme.Children.Add( ThemeStyles.State( States.PointerOver, TemplatedControl.BackgroundProperty, Brushes.TrackHover ) );
        theme.Children.Add( ThemeStyles.State( States.Checked, TemplatedControl.BackgroundProperty, Brushes.Accent ) );
        theme.Children.Add( ThemeStyles.States( States.Checked, States.PointerOver, TemplatedControl.BackgroundProperty, Brushes.AccentHover ) );
        theme.Children.Add( ThemeStyles.Part( null, PartNames.Knob, Visual.RenderTransformProperty, KnobAt( 0 ) ) );
        theme.Children.Add( ThemeStyles.Part( States.Checked, PartNames.Knob, Visual.RenderTransformProperty, KnobAt( KnobTravel ) ) );
        AddDisabledAndRing( theme );

        return theme;
    }

    /// <summary>The space between the knob and the track's edge.</summary>
    private double KnobInset => (Metrics.SwitchHeight - Metrics.SwitchKnob) / 2;

    /// <summary>How far the knob moves from off to on.</summary>
    private double KnobTravel => Metrics.SwitchWidth - Metrics.SwitchKnob - 2 * KnobInset;

    private static TransformOperations KnobAt( double x )
    {
        var builder = TransformOperations.CreateBuilder( 1 );
        builder.AppendTranslate( x, 0 );

        return builder.Build( );
    }

    /// <summary>A capsule track with a round knob at its start, moved to its end when checked, and the kit's focus ring.</summary>
    private Panel SwitchTemplate( CheckBox check, INameScope scope )
    {
        var knob = new Border
        {
            Name = PartNames.Knob,
            Width = Metrics.SwitchKnob,
            Height = Metrics.SwitchKnob,
            CornerRadius = new CornerRadius( Metrics.SwitchKnob / 2 ),
            Margin = new Thickness( KnobInset ),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            BoxShadow = BoxShadows.Parse( KnobShadow ),
            [!Border.BackgroundProperty] = check[!TemplatedControl.ForegroundProperty]
        };

        var track = new Border
        {
            Name = PartNames.Track,
            Child = knob,
            CornerRadius = new CornerRadius( Metrics.SwitchHeight / 2 ),
            [!Border.BackgroundProperty] = check[!TemplatedControl.BackgroundProperty]
        };

        if ( Motion.Enabled )
        {
            var slide = new TransformOperationsTransition
            {
                Property = Visual.RenderTransformProperty,
                Duration = Motion.Control,
                Easing = new CubicEaseOut( )
            };

            knob.Transitions = [slide];
            track.Transitions = ControlTransitions( Border.BackgroundProperty );
        }

        var ring = FocusRingPart( track.CornerRadius );
        knob.RegisterInNameScope( scope );
        track.RegisterInNameScope( scope );
        ring.RegisterInNameScope( scope );

        return new Panel { Children = { track, ring } };
    }
}
