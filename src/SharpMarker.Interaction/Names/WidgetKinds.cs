namespace SharpMarker.Interaction.Names;

public static partial class WidgetKinds
{
    public const string HelpTyping = "HelpTyping";

    public const string HelpGesture = "HelpGesture";

    public const string ActionButton = "ActionButton";

    public const string Button = "Button";

    public const string Command = "Command";

    public const string DragRow = "DragRow";

    public const string DropLine = "DropLine";

    public const string Eyedropper = "Eyedropper";

    public const string Handle = "handle";

    public const string Hint = "Hint";

    public const string Label = "Label";

    public const string Marquee = "marquee";

    /// <summary>A notice card's first line, what happened: semibold, in the ink.</summary>
    public const string NoticeHeading = "NoticeHeading";

    /// <summary>A notice card's second line, the facts under its heading: smaller and quieter.</summary>
    public const string NoticeDetail = "NoticeDetail";

    /// <summary>A bar beside a notice's message that marks it as a problem, in the warning orange.</summary>
    public const string NoticeMark = "NoticeMark";

    public const string PageCard = "PageCard";

    /// <summary>The palette's search field: its filled plate, the magnifier when no step is open and the clear button once text is typed.</summary>
    public const string SearchField = "SearchField";

    public const string Panel = "Panel";

    public const string PanelHeader = "PanelHeader";

    public const string SectionHeader = "SectionHeader";

    public const string Separator = "Separator";

    public const string Swatch = "Swatch";

    public const string TextField = "TextField";

    public const string Tooltip = "Tooltip";

    public const string ValueField = "ValueField";

    public const string WrapHandle = "wrap-handle";

    /// <summary>A row label in the label column.</summary>
    public const string Caption = "Caption";

    /// <summary>A muted caption: a small hint, such as why a row is unavailable.</summary>
    public const string CaptionHint = "CaptionHint";

    /// <summary>A colour property with its swatch and value.</summary>
    public const string ColorField = "ColorField";

    /// <summary>A column of widgets, which the painter does not draw.</summary>
    public const string Column = "Column";

    /// <summary>A grip that starts a drag, such as a reorderable row's; a selection's handles are <see cref="Handle"/>.</summary>
    public const string DragGrip = "Handle";

    /// <summary>A scrolling list of widgets, which the painter does not draw.</summary>
    public const string List = "List";

    /// <summary>A popover of widgets, which the painter does not draw.</summary>
    public const string Popover = "Popover";

    /// <summary>A row of widgets, whose panel the painter draws as <see cref="Panel"/>.</summary>
    public const string Row = "Row";

    /// <summary>A slider with its track, knob and value.</summary>
    public const string Slider = "Slider";

    /// <summary>Empty space in a packed row.</summary>
    public const string Spacer = "Spacer";

    /// <summary>Widgets stacked over each other, which the painter does not draw.</summary>
    public const string Stack = "Stack";

    /// <summary>A button that is on or off.</summary>
    public const string Toggle = "Toggle";
}
