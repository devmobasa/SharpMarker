using System.Collections.Immutable;
using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChinesePenFeelText : PenFeelText
{
    private readonly string _smoothing;

    private readonly string _stepped;

    private readonly string _detection;

    public SimplifiedChinesePenFeelText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        SmoothingLabel = transform( "平滑" );
        DetectionLabel = transform( "形状识别" );
        _smoothing = transform( "平滑：{0}（点击调整）" );
        _detection = transform( "平滑：{0} · 形状识别：{1}（点击调整）" );
        _stepped = transform( "{0}：{1}（{2}/{3}）" );
        Smoothing =
        [
            (transform( "关" ), transform( "笔画保持原样" )),
            (transform( "最弱" ), transform( "消除细微抖动" )),
            (transform( "轻度" ), transform( "消除小幅晃动" )),
            (transform( "中" ), transform( "稳定手部抖动" )),
            (transform( "强" ), transform( "平滑明显抖动" )),
            (transform( "更强" ), transform( "同时平滑小转角" )),
            (transform( "最强" ), transform( "最平滑；尖角会变柔和" ))
        ];
        Detection =
        [
            (transform( "精确" ), transform( "仅将近乎完美的笔画识别为形状" )),
            (transform( "谨慎" ), transform( "将清晰的笔画识别为形状" )),
            (transform( "均衡" ), transform( "将多数有意绘制的笔画识别为形状" )),
            (transform( "宽松" ), transform( "将粗略笔画识别为形状" )),
            (transform( "非常宽松" ), transform( "连快速涂画也可识别为形状" ))
        ];
    }

    public override string SmoothingLabel { get; }

    public override string DetectionLabel { get; }

    public override ImmutableArray<(string Name, string Hint)> Smoothing { get; }

    public override ImmutableArray<(string Name, string Hint)> Detection { get; }

    public override string Summary( int smoothing, int? detection )
    {
        var name = Smoothing[Math.Clamp( smoothing, 0, Smoothing.Length - 1 )].Name;
        if ( detection is not { } level )
        {
            return string.Format( CultureInfo.InvariantCulture, _smoothing, name );
        }

        var detectionName = Detection[Math.Clamp( level, 0, Detection.Length - 1 )].Name;

        return string.Format( CultureInfo.InvariantCulture, _detection, name, detectionName );
    }

    public override string Stepped( string label, string level, int value, int maximum ) =>
        string.Format( CultureInfo.InvariantCulture, _stepped, label, level, value, maximum );
}
