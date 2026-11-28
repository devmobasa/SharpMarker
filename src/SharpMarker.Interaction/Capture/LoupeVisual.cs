using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Capture;

/// <summary>What a loupe magnifies.</summary>
public enum LoupeSource
{
    /// <summary>The canvas under the chrome, as a region screenshot crops it.</summary>
    Canvas,

    /// <summary>The screen as composed, chrome and colour profile included, as the eyedropper's click reads it.</summary>
    Screen
}

/// <summary>
/// Wayscriber's pixel loupe by <paramref name="Pointer"/>: the pixels around it, each magnified to a cell, the one under it outlined, and its
/// colour as a swatch and hex code. The region picker and the eyedropper share it and its one painter; the <paramref name="Source"/> says
/// which pixels it reads.
/// </summary>
public sealed record LoupeVisual( Point2 Pointer, LoupeSource Source = LoupeSource.Canvas )
{
    /// <summary>Pixels along each side of the grid; the middle one is under the pointer.</summary>
    public const int Pixels = 11;

    /// <summary>The side of one magnified pixel, in logical pixels.</summary>
    public const float Cell = 8;

    /// <summary>The space between the panel's edge and the grid, in logical pixels.</summary>
    public const float Padding = 6;

    /// <summary>The band below the grid that holds the swatch and the hex code, in logical pixels.</summary>
    public const float LabelHeight = 24;

    /// <summary>The side of the magnified grid, in logical pixels.</summary>
    public const float GridSize = Pixels * Cell;

    /// <summary>How far the panel sits from the pointer, in logical pixels.</summary>
    private const float Gap = 18;

    /// <summary>The panel's least distance from the output's edges, in logical pixels.</summary>
    private const float Margin = 4;

    private const float PanelWidth = GridSize + 2 * Padding;

    private const float PanelHeight = GridSize + LabelHeight + 2 * Padding;

    /// <summary>
    /// The panel below and right of the pointer, on the other side where it would leave the output, and kept inside it, as wayscriber places
    /// it, on whole pixels. None on an output too small to keep it off the pointer, whose pixel the eyedropper reads as shown.
    /// </summary>
    internal static Rect2? Panel( Point2 pointer, Size2 viewport )
    {
        var left = pointer.X + Gap;
        var top = pointer.Y + Gap;
        if ( left + PanelWidth > viewport.Width )
        {
            left = pointer.X - Gap - PanelWidth;
        }

        if ( top + PanelHeight > viewport.Height )
        {
            top = pointer.Y - Gap - PanelHeight;
        }

        // Whole pixels keep each magnified pixel a whole cell on the output.
        left = MathF.Round( Math.Clamp( left, Margin, MathF.Max( viewport.Width - PanelWidth - Margin, Margin ) ) );
        top = MathF.Round( Math.Clamp( top, Margin, MathF.Max( viewport.Height - PanelHeight - Margin, Margin ) ) );
        var panel = new Rect2( left, top, left + PanelWidth, top + PanelHeight );

        return panel.Contains( pointer ) ? null : panel;
    }

    /// <summary>Adds the loupe by the pointer in its <paramref name="panel"/> as <paramref name="owner"/>'s node, reading <paramref name="source"/>.</summary>
    internal static void Add( DisplayListBuilder builder, string owner, Point2 pointer, Rect2? panel, LoupeSource source = LoupeSource.Canvas )
    {
        if ( panel is { } shown )
        {
            builder.Add( new( new( NodeLayer.Overlay, owner, 0 ), shown, NodeSpace.Screen, new LoupeVisual( pointer, source ) ) );
        }
    }
}
