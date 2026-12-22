using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;

namespace SharpMarker.Configurator.Tests;

/// <summary>Tabs through a window with real key presses and checks, with pixels, that each stop shows a focus indicator.</summary>
internal sealed class FocusPass( Window window )
{
    private const int MaximumStops = 1500;

    private const int RingReach = 6;

    private const int BytesPerPixel = 4;

    internal Window Window { get; } = window;

    /// <summary>The element that has keyboard focus now.</summary>
    internal Control? Focused => TopLevel.GetTopLevel( Window )?.FocusManager?.GetFocusedElement( ) as Control;

    /// <summary>
    /// Starts with nothing focused, so the first Tab lands on the window's first stop, and presses Tab until focus comes back to a stop
    /// it has seen, or leaves the window.
    /// </summary>
    internal List<Control> Tab( )
    {
        TopLevel.GetTopLevel( Window )!.FocusManager!.Focus( null );

        var start = Focused;
        var stops = new List<Control>( );
        for ( var press = 0; press < MaximumStops; press++ )
        {
            Window.KeyPress( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );
            var focused = Focused;
            if ( focused is null || ReferenceEquals( focused, start ) || stops.Contains( focused ) )
            {
                break;
            }

            stops.Add( focused );
        }

        return stops;
    }

    /// <summary>Whether focusing <paramref name="stop"/> by keyboard changes the pixels in and around it, compared with no focus at all.</summary>
    internal bool ShowsFocus( Control stop )
    {
        stop.Focus( NavigationMethod.Tab );
        var focused = Capture( );
        var area = Area( stop );
        TopLevel.GetTopLevel( Window )!.FocusManager!.Focus( null );

        var plain = Capture( );

        return Differs( focused, plain, area );
    }

    /// <summary>Whether <paramref name="stop"/> is an enabled, visible control inside the window.</summary>
    internal bool IsUsable( Control stop )
    {
        var origin = stop.TranslatePoint( new Point( 0, 0 ), Window );

        return stop is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true, Bounds.Width: > 0 } && origin is { } at &&
               at.X < Window.Bounds.Width && at.Y < Window.Bounds.Height && at.X + stop.Bounds.Width > 0 && at.Y + stop.Bounds.Height > 0;
    }

    /// <summary>The enabled, visible controls of a window that a person can operate, each composite control counted once.</summary>
    internal static IEnumerable<Control> Interactive( Control window ) => window
        .GetVisualDescendants( )
        .OfType<Control>( )
        .Where( control => control is Button or ToggleButton or TextBox or ComboBox or Slider or NumericUpDown )
        .Where( control => control is not RepeatButton && control is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true, Focusable: true } )
        .Where( control => control.GetVisualAncestors( ).OfType<Control>( ).All( ancestor => ancestor is not ComboBox and not NumericUpDown ) );

    /// <summary>What a failure calls a control - its type and its name, or its parent's type when it has none.</summary>
    internal static string Describe( Control control ) => control.GetType( ).Name + ":" + (control.Name ?? control.Parent?.GetType( ).Name);

    private PixelRect Area( Control stop )
    {
        var outer = stop
            .GetVisualAncestors( )
            .OfType<Control>( )
            .TakeWhile( ancestor => ancestor is not ScrollViewer )
            .FirstOrDefault( IsComposite ) ?? stop;

        var origin = outer.TranslatePoint( new Point( 0, 0 ), Window )!.Value;

        return new PixelRect(
            ( int ) origin.X - RingReach,
            ( int ) origin.Y - RingReach,
            ( int ) outer.Bounds.Width + 2 * RingReach,
            ( int ) outer.Bounds.Height + 2 * RingReach );
    }

    private static bool IsComposite( Control control ) => control is NumericUpDown or ComboBox or ColorField or SliderField or ListEditor;

    private (byte[] Bytes, int Stride) Capture( )
    {
        Window.UpdateLayout( );
        AvaloniaHeadlessPlatform.ForceRenderTimerTick( 2 );
        using var frame = Window.CaptureRenderedFrame( )!;
        using var locked = frame.Lock( );
        var bytes = new byte[locked.RowBytes * locked.Size.Height];
        Marshal.Copy( locked.Address, bytes, 0, bytes.Length );

        return (bytes, locked.RowBytes);
    }

    private static bool Differs( (byte[] Bytes, int Stride) first, (byte[] Bytes, int Stride) second, PixelRect area )
    {
        var height = first.Bytes.Length / first.Stride;
        var width = first.Stride / BytesPerPixel;
        for ( var y = Math.Max( 0, area.Y ); y < Math.Min( height, area.Bottom ); y++ )
        {
            for ( var x = Math.Max( 0, area.X ); x < Math.Min( width, area.Right ); x++ )
            {
                var at = y * first.Stride + x * BytesPerPixel;
                if ( !first.Bytes.AsSpan( at, BytesPerPixel ).SequenceEqual( second.Bytes.AsSpan( at, BytesPerPixel ) ) )
                {
                    return true;
                }
            }
        }

        return false;
    }
}
