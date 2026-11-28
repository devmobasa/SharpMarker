using System.Globalization;
using SharpMarker.Domain;
using SharpMarker.Interaction.Widgets;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// The panel visual language shared by Properties and the canvas menu: a muted header, small uppercase section headers over thin
/// rules, a label column and a value column (<see cref="PanelGrid"/>), quiet resting plates and the accent for choices and focus.
/// Colours are flat; nothing here uses a gradient.
/// </summary>
internal sealed partial class ChromePainter
{
    private SKColor Hover => _context.Palette.Hover;

    private SKColor Raised => _context.Palette.Raised;

    private SKColor RaisedHover => _context.Palette.RaisedHover;

    private SKColor PressedPlate => _context.PressedPlate;

    private SKColor CheckedPlate => _context.CheckedPlate;

    private SKColor Muted => _context.Palette.Muted;

    private SKColor Soft => _context.Palette.Soft;

    private SKColor Heading => _context.Palette.Heading;

    private SKColor Rule => Edge( 24 );

    private SKColor Danger => _context.Palette.Danger;

    private SKColor DangerPlate => _context.Palette.DangerPlate;

    private SKColor DangerHover => _context.Palette.DangerHover;

    // White text on these greens stays readable (contrast above 4.5:1).
    private static readonly SKColor Positive = new( 30, 122, 68 );

    private static readonly SKColor PositiveHover = new( 36, 138, 78 );

    private static readonly SKColor PositivePressed = new( 24, 100, 56 );

    private SKColor LinkInk => _context.LinkInk;

    private SKColor KeyChip => _context.Palette.KeyChip;

    /// <summary>Text and icons on the panel and its plates.</summary>
    private SKColor Ink => _context.Ink;

    private SKColor InkSoft => _context.Palette.InkSoft;

    /// <summary>Translucent edges and lines: <see cref="ChromePalette.Edge"/> at <paramref name="alpha"/>.</summary>
    private SKColor Edge( byte alpha ) => _context.Edge( alpha );
}
