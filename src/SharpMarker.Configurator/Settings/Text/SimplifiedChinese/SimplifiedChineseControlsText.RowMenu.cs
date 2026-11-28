using System.Globalization;

namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseControlsText : ControlsText
{
    public override string CopySettingKey => "复制设置键名";

    public override string DefaultCaption( string value ) => $"默认 {value}";

    public override string ResetDefault( string value ) => $"重置为默认值（{value}）";
}
