using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

internal enum WhatsNewEntryId
{
    Language, PaletteRows, DragTools, ClickHighlight
}

internal abstract class WhatsNewText( IReadOnlyDictionary<WhatsNewEntryId, (string Title, string Description)> descriptions,
    Func<string, string>? transform = null )
{
    internal static ImmutableArray<(WhatsNewEntryId Id, ConfiguratorFieldTarget Target)> Entries { get; } =
    [
        (WhatsNewEntryId.Language, ConfiguratorFieldTarget.Language),
        (WhatsNewEntryId.PaletteRows, new( ConfiguratorSections.Overlay, PaletteRowLimits.Key )),
        (WhatsNewEntryId.DragTools, new( DragSettingNames.Drawing, DragSettingNames.DragTools )),
        (WhatsNewEntryId.ClickHighlight, ConfiguratorFieldTarget.ClickHighlight)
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
            [WhatsNewEntryId.PaletteRows] = ("Command palette rows", "Choose how many results the command palette shows before it scrolls."),
            [WhatsNewEntryId.DragTools] = ("Drag shortcuts", "Choose the drawing tool for each mouse button and modifier."),
            [WhatsNewEntryId.ClickHighlight] = ("Click highlight", "Show a ring around the pointer when you click on the canvas.")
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
            [WhatsNewEntryId.PaletteRows] = ("命令面板行数", "设置命令面板滚动前最多显示多少条结果。"),
            [WhatsNewEntryId.DragTools] = ("拖动快捷键", "为每种鼠标按键和修饰键组合选择绘图工具。"),
            [WhatsNewEntryId.ClickHighlight] = ("点击高亮", "在画布上点击时，在指针周围显示圆环。")
        };
}
