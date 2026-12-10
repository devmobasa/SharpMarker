using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Capture;

/// <summary>
/// Wayscriber's window choice. Once the compositor has listed windows, Space switches to choosing them: each is framed faintly, the one under
/// the pointer is outlined, Super+arrows move the outline to the nearest window that way and Enter or a click picks it. Space again returns to
/// dragging a region. Area mode keeps this version's outline of the window under the pointer, which a click picks.
/// </summary>
internal sealed partial class RegionPickerSurface
{
    /// <summary>How much a window's distance across the arrow's direction counts against it, beside its distance along it, as in wayscriber.</summary>
    private const float AcrossWeight = 1.75f;

    /// <summary>Space has the picker choose windows rather than drag a region.</summary>
    private bool _choosingWindows;

    /// <summary>The outlined window in <see cref="IRegionPickerContext.Windows"/>: the one under the pointer, or the one the arrows reached.</summary>
    private int? _chosen;

    /// <summary>A press made while choosing windows, whose release picks; a release whose press dragged a region before Space picks nothing.</summary>
    private bool _windowPress;

    private bool ChoosingWindows => WindowOnly || _choosingWindows;

    private Rect2? Chosen
    {
        get
        {
            if ( _chosen is { } index && index < app.Windows.Length )
            {
                return app.Windows[index];
            }

            return WindowOnly && app.Ready ? app.WindowAt( _pointer )?.Screen : null;
        }
    }

    private Outcome WindowKey( KeyEvent key )
    {
        // A held Space repeats; only its first press switches, so holding it cannot flicker between the two.
        if ( AllowsWindowToggle && key.Key == KeyCode.Space )
        {
            return key.Repeat ? Outcome.Consumed : ToggleWindows( );
        }

        if ( ChoosingWindows && app.Ready && key.Key == KeyCode.Enter && Chosen is { } window )
        {
            return app.Choose( window );
        }

        if ( ChoosingWindows && app.Ready && key.Mods.HasFlag( Modifiers.Super ) && Direction( key.Key ) is { } direction )
        {
            _chosen = Step( app.Windows, _chosen, Chosen?.Center ?? _pointer, direction ) ?? _chosen;
        }

        return Outcome.Consumed;
    }

    /// <summary>Switches between dragging a region and choosing windows, once windows are listed; a drag under way ends, as in wayscriber.</summary>
    private Outcome ToggleWindows( )
    {
        if ( !app.Ready || app.Windows.IsEmpty )
        {
            return Outcome.Consumed;
        }

        _choosingWindows = !_choosingWindows;
        _anchor = null;
        _windowPress = false;
        _chosen = _choosingWindows ? app.WindowIndexAt( _pointer ) : null;

        return Outcome.Consumed;
    }

    /// <summary>A click picks the window under it; where none is, the picker stays open.</summary>
    private Outcome WindowButton( PointerButton button )
    {
        _pointer = button.Position;
        _chosen = app.WindowIndexAt( button.Position );
        if ( button.Pressed )
        {
            _windowPress = true;

            return Outcome.Consumed;
        }

        var pressed = _windowPress;
        _windowPress = false;

        return pressed && app.Ready && Chosen is { } window ? app.Choose( window ) : Outcome.Consumed;
    }

    /// <summary>Every listed window framed, the chosen one outlined and its size by the pointer, and the legend for these keys.</summary>
    private ScreenRegionVisual WindowsVisual( Size2 viewport )
    {
        var chosen = Chosen;
        var readout = Readout( chosen );
        var (chip, _) = PlaceReadout( readout, null, viewport );

        var keys = WindowOnly ? app.UiText.Capture.QuestionWindowLegend : app.UiText.Capture.WindowLegend;
        var legend = app.Ready ? Legend( keys ) : app.UiText.Capture.FreezingTheScreen;

        return new( chosen, legend, chosen is not null, readout, chip, app.Windows );
    }

    private static Vector2? Direction( KeyCode key ) => key switch
    {
        KeyCode.ArrowLeft => new( -1, 0 ),
        KeyCode.ArrowRight => new( 1, 0 ),
        KeyCode.ArrowUp => new( 0, -1 ),
        KeyCode.ArrowDown => new( 0, 1 ),
        _ => null
    };

    /// <summary>
    /// The window an arrow moves to from <paramref name="origin"/>, the chosen window's centre or else the pointer: of the windows whose centre
    /// lies that way, the one nearest along the arrow plus 1.75 times across it. Windows are listed topmost first, so the topmost wins a tie.
    /// </summary>
    internal static int? Step( ImmutableArray<Rect2> windows, int? current, Point2 origin, Vector2 direction )
    {
        int? best = null;
        var bestScore = float.PositiveInfinity;
        for ( var index = 0; index < windows.Length; index++ )
        {
            var offset = windows[index].Center - origin;
            var along = offset.X * direction.X + offset.Y * direction.Y;
            if ( index == current || along <= 0 )
            {
                continue;
            }

            var score = along + MathF.Abs( offset.X * direction.Y - offset.Y * direction.X ) * AcrossWeight;
            if ( score < bestScore )
            {
                best = index;
                bestScore = score;
            }
        }

        return best;
    }
}
