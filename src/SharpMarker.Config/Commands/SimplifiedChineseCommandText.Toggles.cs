namespace SharpMarker.Config;

/// <summary>Translated labels for what each toggle does next; the toggle's stable caption stays its name in Help and Settings.</summary>
public sealed partial class SimplifiedChineseCommandText : CommandText
{
    private static IEnumerable<KeyValuePair<CommandId, CommandCaption>> WithToggleLabels( IEnumerable<KeyValuePair<CommandId, CommandCaption>> captions )
    {
        var labels = ToggleCaptions( );
        foreach ( var (id, caption) in captions )
        {
            if ( labels.TryGetValue( id.Value, out var toggle ) )
            {
                yield return new( id, caption with { Toggle = toggle } );

                continue;
            }

            yield return new( id, caption );
        }
    }

    private static Dictionary<string, ToggleLabels> ToggleCaptions( ) => new( StringComparer.Ordinal )
    {
        [CommandIds.ToolbarToggleToolbar] = new( "显示工具栏", "隐藏工具栏" ),
        [CommandIds.PresentToggleStatusBar] = new( "显示状态栏", "隐藏状态栏" ),
        [CommandIds.PresentToggleFloatingBadge] = new( "显示浮动画板/页面标记", "隐藏浮动画板/页面标记" ),
        [CommandIds.PresentToggleZoomChip] = new( "显示缩放标签片", "隐藏缩放标签片" ),
        [CommandIds.PresentTogglePresenterTimer] = new( "显示演示计时器", "隐藏演示计时器" ),
        [CommandIds.PresentPausePresenterTimer] = new( "启动演示计时器", "暂停演示计时器" ),
        [CommandIds.PresentToggleInputHud] = new( "显示输入提示", "隐藏输入提示" ),
        [CommandIds.PresentToggleClickHighlights] = new( "显示点击高亮", "隐藏点击高亮" ),
        [CommandIds.PresentToggleLaserPointer] = new( "开启激光指示", "关闭激光指示" ),
        [CommandIds.PresentToggleHighlightPointer] = new( "开启高亮指针", "关闭高亮指针" ),
        [CommandIds.PresentToggleSpotlight] = new( "开启聚光灯", "关闭聚光灯" ),
        [CommandIds.PresentTogglePresenterMode] = new( "进入演示模式", "退出演示模式" ),
        [CommandIds.PresentToggleFocusMode] = new( "进入专注模式", "退出专注模式" ),
        [CommandIds.PresentTogglePassthrough] = new( "开启穿透", "关闭穿透" ),
        [CommandIds.PresentPassthroughDrawToggle] = new( "穿透时绘制", "停止穿透时绘制" ),
        [CommandIds.PresentToggleStrokeHalo] = new( "开启笔迹光晕", "关闭笔迹光晕" ),
        [CommandIds.PresentToggleSmartGuides] = new( "开启智能参考线", "关闭智能参考线" ),
        [CommandIds.ZoomToggleFreeze] = new( "冻结屏幕", "恢复实时画面" ),
        [CommandIds.ZoomToggleFreezeMonitor] = new( "冻结此显示器", "恢复实时画面" ),
        [CommandIds.ZoomToggleZoomLock] = new( "锁定缩放", "解锁缩放" ),
        [CommandIds.BackgroundToggleWhiteboard] = new( "转到白板", "离开白板" ),
        [CommandIds.BackgroundToggleBlackboard] = new( "转到黑板", "离开黑板" ),
        [CommandIds.BoardsPinBoard] = new( "固定画板", "取消固定画板" ),
        [CommandIds.ToolShapePen] = new( "形状画笔", "返回画笔" ),
        [CommandIds.ToolEraserMode] = new( "使用像素橡皮擦", "使用对象橡皮擦" ),
        [CommandIds.StyleTextBold] = new( "粗体", "取消粗体" ),
        [CommandIds.StyleTextItalic] = new( "斜体", "取消斜体" ),
        [CommandIds.StyleTextHalo] = new( "开启文本光晕", "关闭文本光晕" ),
        [CommandIds.StyleToggleFill] = new( "开启填充", "关闭填充" ),
        [CommandIds.ArrowToggleNumberedArrows] = new( "开启编号箭头", "关闭编号箭头" )
    };
}
