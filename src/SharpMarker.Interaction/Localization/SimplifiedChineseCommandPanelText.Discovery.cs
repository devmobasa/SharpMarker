using System.Globalization;
namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseCommandPanelText : CommandPanelText
{
    public override string DefaultShortcutSeparator => "、";

    public override string ProfileCaption( SharpMarker.Config.ColorProfile profile ) => profile switch
    {
        SharpMarker.Config.ColorProfile.Print => "打印",
        SharpMarker.Config.ColorProfile.HighContrast => "高对比度",
        _ => "常规"
    };

    public override string Suggested => "建议";

    public override string AllCommands => "所有命令";

    public override string PaletteActions( bool bindable, bool changed, bool hasKeys, string defaults )
    {
        var parts = new List<string> { "Enter 运行" };
        if ( bindable )
        {
            parts.Add( "Ctrl+E 更改快捷键" );
        }

        if ( bindable && changed )
        {
            parts.Add( $"Ctrl+R 重置为 {defaults}" );
        }

        if ( bindable && hasKeys )
        {
            parts.Add( "Ctrl+Delete 移除" );
        }

        parts.Add( "Escape 关闭" );

        return string.Join( " · ", parts );
    }

    public override string ShortcutChip( string key, bool yours ) => key + " · " + (yours ? "自定" : "默认");

    public override string SavedTime( DateTimeOffset saved ) => $"已保存 {saved.ToLocalTime( ):HH:mm}";

    public override string VersionAvailable( string version ) => $"版本 {version} 可用";

    public override string UpToDate( int hours ) => $"已是最新版本 · {hours} 小时前";
}
