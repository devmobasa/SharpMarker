using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

internal enum WhatsNewEntryId
{
    Language, ControlsDodge, InputHud, ClickHighlight, OcrLanguages
}

internal abstract class WhatsNewText( IReadOnlyDictionary<WhatsNewEntryId, (string Title, string Description)> descriptions,
    Func<string, string>? transform = null )
{
    internal static ImmutableArray<(WhatsNewEntryId Id, ConfiguratorFieldTarget Target)> Entries { get; } =
    [
        (WhatsNewEntryId.Language, ConfiguratorFieldTarget.Language),
        (WhatsNewEntryId.ControlsDodge, ParseTarget( SettingsCatalogNames.OverlayControlsDodge )),
        (WhatsNewEntryId.InputHud, ConfiguratorFieldTarget.InputHud),
        (WhatsNewEntryId.ClickHighlight, ConfiguratorFieldTarget.ClickHighlight),
        (WhatsNewEntryId.OcrLanguages, ParseTarget( SettingsCatalogNames.CaptureOcrLanguages ))
    ];

    internal abstract string TryIt { get; }

    internal abstract string Dismiss { get; }

    internal abstract string Version( string version );

    internal abstract string TryFeature( string title );

    internal (string Title, string Description) For( WhatsNewEntryId id )
    {
        var (title, description) = descriptions[id];

        return (Text( title ), Text( description ));
    }

    protected string Text( string value ) => transform?.Invoke( value ) ?? value;

    protected string Format( string format, string value ) => string.Format( CultureInfo.CurrentCulture, Text( format ), value );

    private static ConfiguratorFieldTarget ParseTarget( string path )
    {
        var target = ConfiguratorFieldTarget.Parse( path );
        if ( target is null )
        {
            throw new InvalidOperationException( $"Unknown What's New setting target '{path}'." );
        }

        return target;
    }
}

internal sealed class EnglishWhatsNewText( Func<string, string>? transform = null ) : WhatsNewText( Words, transform )
{
    internal override string TryIt => Text( "Try it" );

    internal override string Dismiss => Text( "Dismiss" );

    internal override string Version( string version ) => Format( "Version {0}", version );

    internal override string TryFeature( string title ) => Format( "Try {0}", title );

    private static readonly IReadOnlyDictionary<WhatsNewEntryId, (string, string)> Words =
        new Dictionary<WhatsNewEntryId, (string, string)>
        {
            [WhatsNewEntryId.Language] = ("Interface language", "Switch Wayscriber between English and Simplified Chinese."),
            [WhatsNewEntryId.ControlsDodge] = ("Controls dodge the pen", "Slide the toolbar and status bar aside while you draw near them."),
            [WhatsNewEntryId.InputHud] = ("Input HUD", "Show pressed keys and mouse clicks as chips for demos and screencasts."),
            [WhatsNewEntryId.ClickHighlight] = ("Click highlight", "Show a ring around the pointer when you click on the canvas."),
            [WhatsNewEntryId.OcrLanguages] = ("Copy text from screen", "Choose the Tesseract languages used to recognize text in a screen region.")
        };
}

internal sealed class SimplifiedChineseWhatsNewText( ) : WhatsNewText( Words )
{
    internal override string TryIt => "试一试";

    internal override string Dismiss => "关闭";

    internal override string Version( string version ) => $"版本 {version}";

    internal override string TryFeature( string title ) => $"试用{title}";

    private static readonly IReadOnlyDictionary<WhatsNewEntryId, (string, string)> Words =
        new Dictionary<WhatsNewEntryId, (string, string)>
        {
            [WhatsNewEntryId.Language] = ("界面语言", "在英语和简体中文之间切换 Wayscriber 的界面语言。"),
            [WhatsNewEntryId.ControlsDodge] = ("控件避让画笔", "在控件附近绘图时，自动移开工具栏和状态栏。"),
            [WhatsNewEntryId.InputHud] = ("输入提示", "在录屏和演示时，用标签片显示按下的按键和鼠标点击。"),
            [WhatsNewEntryId.ClickHighlight] = ("点击高亮", "在画布上点击时，在指针周围显示圆环。"),
            [WhatsNewEntryId.OcrLanguages] = ("复制屏幕文字", "选择识别屏幕区域文字时使用的 Tesseract 语言。")
        };
}
