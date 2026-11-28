namespace SharpMarker.Configurator;

public sealed class SimplifiedChineseSettingsStructureText : SettingsStructureText
{
    public override IReadOnlyDictionary<string, SectionText> Groups { get; } = new Dictionary<string, SectionText>
    {
        [StructureNames.General] = new( "常规", "此功能的初始设置。" ),
        [StructureNames.Tablet] = new( "数位板", "此功能的初始设置。" ),
        [StructureNames.Opening] = new( "打开时", "初始背景和颜色配置。" ),
        [StructureNames.Monitors] = new( "多个显示器", "从哪个显示器打开、在显示器之间移动、覆盖全部显示器，以及每个显示器一个页面。" ),
        [StructureNames.Zoom] = new( "缩放标签片", "缩放控件、位置、间距、字体和颜色。" ),
        [StructureNames.Status] = new( "状态栏", "状态栏显示的内容，以及是否响应点击。" ),
        [StructureNames.Badges] = new( "标记", "冻结标签片、浮动画板标记和活动显示器名称。" ),
        [StructureNames.StatusLook] = new( "状态栏外观", "状态栏的角落、字体、间距、圆点和颜色。" ),
        [StructureNames.Menus] = new( "命令面板与菜单", "面板动画、提示、菜单和快捷键。" ),
        [StructureNames.Messages] = new( "消息", "信息、结果通知，以及等待您选择的待决定消息。" ),
        [StructureNames.Spotlight] = new( "聚光灯", "放大倍数、调暗和柔和边缘。" ),
        [StructureNames.Presenter] = new( "演示", "演示模式隐藏的控件。" ),
        [StructureNames.Help] = new( "帮助", "帮助叠层的文字、间距和颜色。" ),
        [StructureNames.Laser] = new( "激光", "激光笔颜色、宽度和淡出时间。" ),
        [StructureNames.Advanced] = new( "高级", "较少改动的选项。" ),
        [StructureNames.Saving] = new( "保存", "是否保存绘图、何时保存未保存的工作，以及撤销历史。" ),
        [StructureNames.Restoring] = new( "恢复", "启动时打开哪个会话，以及恢复哪些内容。" ),
        [StructureNames.SessionFiles] = new( "文件", "备份、压缩和保存写入的最大文件。" ),
        [StructureNames.Ink] = new( "笔迹", "初始颜色、粗细、荧光笔不透明度和光晕。" ),
        [StructureNames.Shapes] = new( "形状与箭头", "箭头、多边形、填充和遮盖。" ),
        [StructureNames.Text] = new( "文本", "字体、字号、字重和文字光晕。" ),
        [StructureNames.Eraser] = new( "橡皮擦", "对象或像素擦除、大小和形状。" ),
        [StructureNames.Recognition] = new( "平滑与识别", "画笔平滑和形状识别。" ),
        [StructureNames.TextRecognition] = new( "文字识别", "截图文字识别的语言。" ),
        [StructureNames.History] = new( "历史与回放", "撤销上限、步数和回放速度。" ),
        [StructureNames.Replay] = new( "保存的回放", "停留、大小、背景、节奏，以及回放范围的长度。" ),
        [StructureNames.Gestures] = new( "拖动工具", "拖动的工具与颜色。" ),
        [StructureNames.Delivery] = new( "文件与交付", "文件名、格式、剪贴板和输出文件夹。" ),
        [StructureNames.Region] = new( "区域选择器", "审阅、区域大小、图例和像素放大。" ),
        [StructureNames.Appearance] = new( "外观", "可见性、布局和工具栏样式。" ),
        [StructureNames.Contents] = new( "内容", "工具栏可见项和工具顺序。" ),
        [StructureNames.Position] = new( "位置与记忆", "工具栏位置、固定和记住状态。" ),
        [StructureNames.Paper] = new( "纸张与布局", "页面大小、方向、适应和边距。" ),
        [StructureNames.Labels] = new( "标签", "可选的页面标签、位置和文字。" ),
        [StructureNames.Updates] = new( "更新", "自动检查、通知和预发布版本。" )
    };

    public override string UsedWhen( string parent ) => $"开启“{parent}”时使用";

    public override string Requires( string parent ) => $"需要“{parent}”";

    public override string UsedWhenChosen( string parent, string choice ) => $"“{parent}”为“{choice}”时使用";

    public override string RequiresChosen( string parent, string choice ) => $"需要“{parent}”为“{choice}”";

    public override string RequiresSwitchAndChoice( string parent, string chosen, string choice ) => $"需要“{parent}”，且“{chosen}”为“{choice}”";

    public override string Advanced( int rows, int changed ) => changed == 0 ? $"高级 · {rows}" : $"高级 · {rows} · {changed} 项已更改";

    public override string Folded( string title, int rows, int changed ) => changed == 0 ? $"{title} · {rows}" : $"{title} · {rows} · {changed} 项已更改";

    public override IReadOnlyDictionary<string, string> Tabs { get; } = new Dictionary<string, string>
    {
        [SettingsTabNames.Opening] = "启动与显示器",
        [SettingsTabNames.Status] = "状态与标记",
        [SettingsTabNames.Zoom] = "缩放标签片",
        [SettingsTabNames.Palette] = "命令面板与帮助",
        [SettingsTabNames.Presenting] = "演示",
        [SettingsTabNames.Ink] = "笔迹与文本",
        [SettingsTabNames.Shapes] = "形状与橡皮擦",
        [SettingsTabNames.History] = "历史与回放",
        [SettingsTabNames.Drag] = "拖动工具",
        [SettingsTabNames.Appearance] = "外观",
        [SettingsTabNames.Contents] = "内容",
        [SettingsTabNames.Position] = "位置与记忆"
    };

    public override string RestartRendering => "缓冲和缩放设置在下次显示时生效。抗锯齿设置立即生效。";

    public override string StatusChoices => "在叠层上通过状态栏快捷选项显示或隐藏的项目会保持不变，直到此处的对应设置更改。";

    public override string RestartDaemon => "信号和防抖改动在重启后台服务后生效。";

    public override string Running => "正在运行";

    public override string NotInstalled => "未安装";

    public override string Conflicts( int count ) => $"{count} 项冲突";

    public override string Taken( int count ) => $"{count} 个按键被 Hyprland 占用";

    public override string Warnings( int count ) => $"{count} 项警告";

    public override string Replay => "▶ 回放";

    public override string AllFonts => "全部";

    public override string MonospaceFonts => "等宽字体";

    public override string ChineseFonts => "中文";

    public override string FindFont => "查找字体…";

    public override string SampleClick => "左键点击";
}
