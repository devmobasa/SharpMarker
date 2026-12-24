namespace SharpMarker.Interaction.Localization;

/// <summary>The screen colour picker's hint and refusal.</summary>
public sealed partial class EyedropperText
{
    public required string CloseTheColorPickerFirst { get; init; }

    public required string ClickAnywhereToPickItsColourEscCancels { get; init; }

    public static EyedropperText English { get; } = new( )
    {
        CloseTheColorPickerFirst = "Close the colour picker first",
        ClickAnywhereToPickItsColourEscCancels = "Click anywhere to pick its colour · Esc cancels"
    };

    public static EyedropperText SimplifiedChinese { get; } = new( )
    {
        CloseTheColorPickerFirst = "先关闭颜色选择器",
        ClickAnywhereToPickItsColourEscCancels = "点击任意位置取色 · Esc 取消"
    };
}
