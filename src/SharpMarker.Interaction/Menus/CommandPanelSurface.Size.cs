using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Menus;

internal sealed partial class CommandPanelSurface
{
    /// <summary>Its own, so that what is left of a scroll never counts towards a resize, nor the other way round.</summary>
    private readonly ScrollAccumulator _sizeWheel = new( );

    /// <summary>The palette's full width, with the margin it keeps from the free area's edges.</summary>
    private const float PaletteRoomWidth = 576;

    /// <summary>Far more than the float error of fractional bounds, and far less than any real part of a row.</summary>
    private const float RowRoundingAllowance = 0.001f;

    /// <summary>The palette is drawn at its chosen size, as far as that fits the output; everything else lays out at its own size.</summary>
    public float CoordinateScale => Id.Value == SurfaceNames.Palette ? Fitted( _app.PaletteScale ) : 1;

    /// <summary>The output and the free area in this surface's own coordinates, as a larger palette has fewer of them to lay out in.</summary>
    private Size2 LayoutSize => SurfaceCoordinates.Scale( _app.Size, 1 / CoordinateScale );

    private Rect2 FreeArea => SurfaceCoordinates.Scale( OutputFreeArea, 1 / CoordinateScale );

    private Rect2 OutputFreeArea => Quick ? _app.FloatingFreeArea : _app.FreeArea;

    /// <summary>The whole rows the panel holds.</summary>
    private int RowCapacity => WholeRows( ContentBounds.Height - Header - Footer );

    /// <summary>What a chosen size must leave room for: the rows asked for, up to the default count. Rows past that give way to the size.</summary>
    private Size2 PaletteRoom => new( PaletteRoomWidth, Header + Footer + RowHeight * Math.Min( _app.PaletteRows, PaletteRowLimits.Default ) );

    private float Fitted( float scale ) => SurfaceCoordinates.FitGrowth( scale, new( OutputFreeArea.Width, OutputFreeArea.Height ), PaletteRoom );

    /// <summary>The whole rows in a height. An exact floor could lose one to the float rounding of fractional bounds and scaled areas.</summary>
    private int WholeRows( float height ) => ( int ) MathF.Floor( height / RowHeight + RowRoundingAllowance );

    /// <summary>Whether the panel was laid out for another output, free area or setting.</summary>
    private bool IsLayoutStale( )
    {
        if ( _lastSize != LayoutSize || _lastFree != FreeArea || _lastPaletteRows != _app.PaletteRows )
        {
            return true;
        }

        return Id.Value == SurfaceNames.Help && _lastHelpStyle != CurrentHelpStyle;
    }

    /// <summary>The panel's height for a number of rows, as far as the free area allows. Help and the palette keep to whole rows, so none is cut.</summary>
    private float PanelHeight( int rows, float padding, float freeHeight )
    {
        var available = MathF.Max( 0, freeHeight - Header - Footer - 2 * padding );
        var whole = Id.Value is SurfaceNames.Help or SurfaceNames.Palette ? WholeRows( available ) * RowHeight : available;
        var rowArea = MathF.Min( rows * RowHeight, whole );

        return MathF.Min( rowArea + Header + Footer + 2 * padding, freeHeight );
    }

    /// <summary>Ctrl+= and Ctrl++ grow the palette, Ctrl+- shrinks it and Ctrl+0 resets it; its own key still closes it, whichever that is.</summary>
    private Outcome? ResizeKey( KeyEvent key )
    {
        if ( Id.Value != SurfaceNames.Palette || !key.Mods.HasFlag( Modifiers.Ctrl ) || IsPaletteKey( key ) )
        {
            return null;
        }

        return key switch
        {
            { Key: KeyCode.Equal, Mods: Modifiers.Ctrl or (Modifiers.Ctrl | Modifiers.Shift) } => Resize( CoordinateScale + SizeSteps.Step ),
            { Key: KeyCode.Minus, Mods: Modifiers.Ctrl } => Resize( CoordinateScale - SizeSteps.Step ),
            { Key: KeyCode.Digit0, Mods: Modifiers.Ctrl } => ResetSize( ),
            _ => null
        };
    }

    /// <summary>Ctrl and the wheel size the palette, a notch to a step; otherwise the wheel scrolls its rows.</summary>
    private Outcome TurnWheel( Scrolled scroll )
    {
        if ( Id.Value == SurfaceNames.Palette && scroll.Mods == Modifiers.Ctrl )
        {
            var notches = _sizeWheel.Take( scroll );

            return notches == 0 ? Outcome.Consumed : Resize( CoordinateScale + notches * SizeSteps.Step );
        }

        ScrollRows( scroll );

        return Outcome.Consumed;
    }

    /// <summary>Goes by the size kept, not the size shown: one the output cannot show would otherwise come back on a larger output.</summary>
    private Outcome ResetSize( ) => _app.PaletteScale == PaletteScaleLimits.Default ? Outcome.Consumed : _app.ResizePalette( PaletteScaleLimits.Default );

    /// <summary>Takes the size asked for, as far as it fits. At a limit nothing changes, so nothing is said and nothing is saved.</summary>
    private Outcome Resize( float scale )
    {
        var size = Fitted( PaletteScaleLimits.Nearest( scale ) );

        return size == CoordinateScale ? Outcome.Consumed : _app.ResizePalette( size );
    }
}
