namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChineseEyedropperText : EyedropperText
{
    public SimplifiedChineseEyedropperText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        CloseTheColorPickerFirst = transform( "先关闭颜色选择器" );
        ClickAnywhereToPickItsColourEscCancels = transform( "点击任意位置取色 · Esc 取消" );
    }

    public override string CloseTheColorPickerFirst { get; }

    public override string ClickAnywhereToPickItsColourEscCancels { get; }
}
