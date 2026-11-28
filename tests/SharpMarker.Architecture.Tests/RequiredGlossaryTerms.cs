namespace SharpMarker.Architecture.Tests;

/// <summary>Unambiguous English terms and the one Chinese translation each must use; homonyms remain contextual review work.</summary>
internal static class RequiredGlossaryTerms
{
    internal readonly record struct Term( string English, string Chinese );

    internal static readonly Term[] Pairs =
    [
        new( "Tool", "工具" ),
        new( "Shape Pen", "形状笔" ),
        new( "Laser pointer", "激光指示" ),
        new( "Rectangle", "矩形" ),
        new( "Ellipse", "椭圆" ),
        new( "Triangle", "三角形" ),
        new( "Parallelogram", "平行四边形" ),
        new( "Rhombus", "菱形" ),
        new( "Polygon", "多边形" ),
        new( "Freeform polygon", "自由多边形" ),
        new( "Arrow", "箭头" ),
        new( "Sticky note", "便签" ),
        new( "Image", "图像" ),
        new( "Black out", "涂黑" ),
        new( "Blur", "模糊" ),
        new( "Pixelate", "像素化" ),
        new( "Opacity", "不透明度" ),
        new( "Radius", "半径" ),
        new( "Monospace", "等宽字体" ),
        new( "Pen feel", "笔感" ),
        new( "Pressure", "压力" ),
        new( "Click highlights", "点击高亮" ),
        new( "Canvas", "画布" ),
        new( "Live desktop", "实时桌面" ),
        new( "Spotlight", "聚光灯" ),
        new( "Magnification", "放大倍数" ),
        new( "Toolbar", "工具栏" ),
        new( "Status bar", "状态栏" ),
        new( "Input HUD", "输入提示" ),
        new( "Command palette", "命令面板" ),
        new( "Font picker", "字体选择器" ),
        new( "Help", "帮助" ),
        new( "Whiteboard", "白板" ),
        new( "Blackboard", "黑板" ),
        new( "Preset slot", "预设槽位" ),
        new( "Clipboard", "剪贴板" ),
        new( "Save session", "保存会话" ),
        new( "Autosave", "自动保存" ),
        new( "Undo", "撤销" ),
        new( "Redo", "重做" ),
        new( "Interface", "界面" ),
        new( "Interface language", "界面语言" ),
        new( "Conflict", "冲突" ),
        new( "Edit as text", "以文本编辑" ),
        new( "Background service", "后台服务" ),
        new( "Active output", "当前输出" )
    ];

    // No approved exceptions today. Each future entry must name one contract member and term, with a reason here.
    internal static readonly (string Member, string English)[] Exceptions = [];

    internal static IEnumerable<Term> Missing( string member, string english, string chinese )
    {
        foreach ( var pair in Pairs )
        {
            if ( ContainsTerm( english, pair.English ) && !chinese.Contains( pair.Chinese, StringComparison.Ordinal ) &&
                 !Exceptions.Contains( (member, pair.English) ) )
            {
                yield return pair;
            }
        }
    }

    private static bool ContainsTerm( string text, string term )
    {
        var start = 0;
        while ( start < text.Length )
        {
            var index = text.IndexOf( term, start, StringComparison.OrdinalIgnoreCase );
            if ( index < 0 )
            {
                return false;
            }

            var end = index + term.Length;
            if ( (index == 0 || !char.IsLetterOrDigit( text[index - 1] )) && (end == text.Length || !char.IsLetterOrDigit( text[end] )) )
            {
                return true;
            }

            start = end;
        }

        return false;
    }
}
