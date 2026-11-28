using SkiaSharp;
using Tessera.Tokens;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// The chrome's resolved Tessera colours. Conversion happens only when these two static palettes are built.
/// Drawing feedback, confirming greens, tooltips, the danger set, the loupe and tool previews keep their specialised colours.
/// </summary>
internal sealed class ChromePalette
{
    internal static readonly ChromePalette Dark = Create( NeutralTokens.Dark, false );

    internal static readonly ChromePalette Light = Create( NeutralTokens.Light, true );

    private static ChromePalette Create( TesseraPalette tokens, bool light )
    {
        // Chrome plates have no border, so the light kit's white controls need a visible neutral fill.
        var lightPlate = ColorMath.Over( tokens.Hover, tokens.Surface );
        var lightPlateHover = ColorMath.Over( tokens.Pressed, tokens.Surface );

        return new( )
        {
            Panel = Color( tokens.Surface ),
            Hover = Color( ColorMath.Over( tokens.Hover, tokens.Surface ) ),
            Raised = Color( light ? lightPlate : tokens.Control ),
            RaisedHover = Color( light ? lightPlateHover : tokens.ControlHover ),
            Ink = Color( tokens.Text ),
            InkSoft = Color( tokens.Text ),
            Muted = Color( tokens.TextFaint ),
            Soft = Color( tokens.TextMuted ),
            Heading = Color( tokens.TextFaint ),
            Edge = Color( tokens.Border ),
            Badge = Color( tokens.Sunken ),
            KeyChip = Color( light ? lightPlate : tokens.Raised ),
            Keycap = Color( tokens.Sunken ),
            CheckEdge = Color( tokens.TextFaint ),
            ScrollTrack = Color( tokens.Track ),
            ScrollThumb = Color( tokens.TextFaint ),
            SliderLabel = Color( tokens.TextMuted ),
            SliderTrack = Color( tokens.Track ),
            FieldTrack = Color( tokens.Track ),
            UnlitBar = Color( tokens.Track ),
            HoveredBar = Color( tokens.TextFaint ),
            PreviewWell = Color( tokens.Sunken ),
            TrackInk = Color( tokens.Track ),
            Danger = light ? new( 192, 36, 46 ) : new( 255, 120, 125 ),
            DangerPlate = light ? new( 251, 226, 228 ) : new( 66, 34, 40 ),
            DangerHover = light ? new( 246, 208, 212 ) : new( 86, 40, 48 ),
            LoupePanel = light ? new( 250, 250, 252, 245 ) : new( 10, 13, 18, 245 ),
            ToolPreviewPanel = light ? new( 250, 250, 252, 230 ) : new( 20, 20, 26, 153 ),
            ToolPreviewInk = light ? new( 28, 30, 36, 242 ) : new( 242, 242, 250, 242 ),
            DefaultAccent = new( tokens.Accent.R, tokens.Accent.G, tokens.Accent.B )
        };
    }

    private static SKColor Color( ArgbColor value ) => new( value.R, value.G, value.B, value.A );

    internal required SharpMarker.Domain.Rgba DefaultAccent { get; init; }

    /// <summary>The surface of panels, menus, the toolbar, the status line, chips and notices.</summary>
    internal required SKColor Panel { get; init; }

    /// <summary>A row or button under the pointer.</summary>
    internal required SKColor Hover { get; init; }

    /// <summary>The quiet plate of a button, field or card at rest.</summary>
    internal required SKColor Raised { get; init; }

    internal required SKColor RaisedHover { get; init; }

    /// <summary>Text and icons on the panel and its plates.</summary>
    internal required SKColor Ink { get; init; }

    /// <summary>Text a little quieter than <see cref="Ink"/>, such as an unchosen choice.</summary>
    internal required SKColor InkSoft { get; init; }

    /// <summary>Disabled text, details and hints.</summary>
    internal required SKColor Muted { get; init; }

    /// <summary>Labels, keys and secondary text.</summary>
    internal required SKColor Soft { get; init; }

    /// <summary>Section headings in panels.</summary>
    internal required SKColor Heading { get; init; }

    /// <summary>The colour of thin translucent edges, rules and separators, each at its own alpha: light on dark chrome, dark on light.</summary>
    internal required SKColor Edge { get; init; }

    internal required SKColor Danger { get; init; }

    internal required SKColor DangerPlate { get; init; }

    internal required SKColor DangerHover { get; init; }

    /// <summary>A menu row's key badge.</summary>
    internal required SKColor Badge { get; init; }

    /// <summary>A key chip in the tour, and a button's shortcut badge.</summary>
    internal required SKColor KeyChip { get; init; }

    /// <summary>The key cap under a radial menu wedge.</summary>
    internal required SKColor Keycap { get; init; }

    /// <summary>An unticked check box's edge.</summary>
    internal required SKColor CheckEdge { get; init; }

    internal required SKColor ScrollTrack { get; init; }

    internal required SKColor ScrollThumb { get; init; }

    /// <summary>The label over a toolbar slider.</summary>
    internal required SKColor SliderLabel { get; init; }

    /// <summary>A toolbar slider's track and ticks.</summary>
    internal required SKColor SliderTrack { get; init; }

    /// <summary>The track of a slider in a panel row.</summary>
    internal required SKColor FieldTrack { get; init; }

    /// <summary>Pen feel's bars above the level.</summary>
    internal required SKColor UnlitBar { get; init; }

    internal required SKColor HoveredBar { get; init; }

    /// <summary>The well Pen feel previews smoothing in.</summary>
    internal required SKColor PreviewWell { get; init; }

    /// <summary>The loupe's plate, behind its magnified pixels and hex readout.</summary>
    internal required SKColor LoupePanel { get; init; }

    /// <summary>The translucent tool preview bubble beside the pointer.</summary>
    internal required SKColor ToolPreviewPanel { get; init; }

    /// <summary>The tool preview's icon and its neutral dot.</summary>
    internal required SKColor ToolPreviewInk { get; init; }

    /// <summary>A compact slider's track.</summary>
    internal required SKColor TrackInk { get; init; }
}
