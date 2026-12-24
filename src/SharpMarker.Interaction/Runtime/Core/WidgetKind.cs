namespace SharpMarker.Interaction.Runtime.Core;

public enum WidgetKind
{
    HelpTyping,
    HelpGesture,
    ActionButton,
    Button,
    Command,
    DragRow,
    DropLine,
    Eyedropper,
    Handle,
    Hint,
    Label,
    Marquee,

    /// <summary>A notice card's first line, what happened: semibold, in the ink.</summary>
    NoticeHeading,

    /// <summary>A notice card's second line, the facts under its heading: smaller and quieter.</summary>
    NoticeDetail,

    /// <summary>A bar beside a notice's message that marks it as a problem, in the warning orange.</summary>
    NoticeMark,

    PageCard,

    /// <summary>The palette's search field: its filled plate, the magnifier when no step is open and the clear button once text is typed.</summary>
    SearchField,

    Panel,
    PanelHeader,
    SectionHeader,
    Separator,
    Swatch,
    TextField,
    Tooltip,
    ValueField,
    WrapHandle,

    /// <summary>A row label in the label column.</summary>
    Caption,

    /// <summary>A muted caption: a small hint, such as why a row is unavailable.</summary>
    CaptionHint,

    /// <summary>A colour property with its swatch and value.</summary>
    ColorField,

    /// <summary>A column of widgets, which the painter does not draw.</summary>
    Column,

    /// <summary>A grip that starts a drag, such as a reorderable row's; a selection's handles are <see cref="Handle"/>.</summary>
    DragGrip,

    /// <summary>A scrolling list of widgets, which the painter does not draw.</summary>
    List,

    /// <summary>A popover of widgets, which the painter does not draw.</summary>
    Popover,

    /// <summary>A row of widgets, whose panel the painter draws as <see cref="Panel"/>.</summary>
    Row,

    /// <summary>A slider with its track, knob and value.</summary>
    Slider,

    /// <summary>Empty space in a packed row.</summary>
    Spacer,

    /// <summary>Widgets stacked over each other, which the painter does not draw.</summary>
    Stack,

    /// <summary>A button that is on or off.</summary>
    Toggle,

    Look,
    Angle,
    RotateHandle,
    VertexHandle,
    Caret
}
