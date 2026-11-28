namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChinesePanelText : PanelText
{
    public SimplifiedChinesePanelText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Help = transform( "帮助" );
        ToolbarHidden = transform( "工具栏已隐藏" );
        Commands = transform( "命令" );
    }

    public override string Help { get; }

    public override string ToolbarHidden { get; }

    public override string Commands { get; }
}
