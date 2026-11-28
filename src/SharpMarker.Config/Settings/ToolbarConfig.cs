using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace SharpMarker.Config;

public sealed partial record ToolbarConfig
{
    public bool Enabled { get; init; } = true;

    public ToolbarLayout Layout { get; init; } = ToolbarLayout.Regular;

    public ToolbarDisplay Display { get; init; } = ToolbarDisplay.Full;

    public bool Visible { get; init; } = true;

    public bool Pinned { get; init; }

    /// <summary>Show the toolbar when the overlay opens. Off, every showing opens with it hidden, whatever the last one left.</summary>
    public bool ShowAtStart { get; init; } = true;

    public float Scale { get; init; } = ToolbarScaleLimits.Default;

    /// <summary>Dim the toolbar to 55% four seconds after the last stroke, as Wayscriber does; it comes back when the pointer reaches it.</summary>
    public bool IdleFade { get; init; } = true;

    public bool UseIcons { get; init; } = true;

    /// <summary>Show each toolbar button's shortest key under its icon, or as a badge beside its label.</summary>
    public bool ShortcutHints { get; init; }

    public bool QuickColors { get; init; } = true;

    public ToolbarStrokeControls StrokeControls { get; init; } = ToolbarStrokeControls.Panel;

    public bool Presets { get; init; } = true;

    /// <summary>
    /// The History island: Undo, Redo and Capture region, as Wayscriber's show_actions_section shows its basic actions. Off hides the three
    /// together and More lists them instead; Customize items hides them one by one.
    /// </summary>
    public bool History { get; init; } = true;

    /// <summary>Show the counted undo and redo rows in the toolbar's Canvas pane.</summary>
    public bool StepSection { get; init; }

    /// <summary>Show the shared history playback pace slider in the toolbar's Canvas pane.</summary>
    public bool StepDelay { get; init; }

    /// <summary>A bubble beside the pointer with the current tool's icon and a dot in its colour at its width, as Wayscriber's show_tool_preview.</summary>
    public bool ShowToolPreview { get; init; }

    public bool ShowPresetToasts { get; init; } = true;

    /// <summary>Remember only the toolbar snapshot; overlay toggle choices are always remembered separately.</summary>
    public bool RememberState { get; init; } = true;

    public float PositionX { get; init; } = 0.5f;

    public float PositionY { get; init; }

    public ImmutableArray<string> HiddenItems { get; init; } = [];

    public ImmutableArray<string> ItemOrder { get; init; } = [];

    /// <summary>What each layout shows differently from the shared values above; null, and not written, when none does.</summary>
    [JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    public ToolbarLayoutOverrides? LayoutOverrides { get; init; }

    public ToolbarConfig Normalize( ) => this with
    {
        Layout = Enum.IsDefined( Layout ) ? Layout : ToolbarLayout.Regular,
        Display = Enum.IsDefined( Display ) ? Display : ToolbarDisplay.Full,
        StrokeControls = Enum.IsDefined( StrokeControls ) ? StrokeControls : ToolbarStrokeControls.Panel,
        Scale = ConfigValues.Clamp( Scale, ToolbarScaleLimits.Minimum, ToolbarScaleLimits.Maximum, ToolbarScaleLimits.Default ),
        PositionX = ConfigValues.Clamp( PositionX, 0, 1, 0.5f ),
        PositionY = ConfigValues.Clamp( PositionY, 0, 1, 0 ),
        HiddenItems = ConfigValues.ItemIds( HiddenItems ),
        ItemOrder = ConfigValues.ItemIds( ItemOrder ),
        LayoutOverrides = LayoutOverrides?.Normalize( )
    };
}
