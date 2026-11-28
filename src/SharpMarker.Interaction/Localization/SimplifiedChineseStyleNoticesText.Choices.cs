using System.Collections.Frozen;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseStyleNoticesText : StyleNoticesText
{
    public override IReadOnlyDictionary<ArrowStyle, string> ArrowStyles { get; }

    public override IReadOnlyDictionary<RedactionMode, string> RedactionModes { get; }

    private static FrozenDictionary<ArrowStyle, string> BuildArrowStyles( Func<string, string> transform ) =>
        new Dictionary<ArrowStyle, string>
        {
            [global::SharpMarker.Domain.ArrowStyle.Standard] = transform( "标准" ),
            [global::SharpMarker.Domain.ArrowStyle.Pointy] = transform( "尖头" ),
            [global::SharpMarker.Domain.ArrowStyle.Curved] = transform( "弯曲" )
        }.ToFrozenDictionary( );

    private static FrozenDictionary<RedactionMode, string> BuildRedactionModes( Func<string, string> transform ) =>
        new Dictionary<RedactionMode, string>
        {
            [RedactionMode.Secure] = transform( "安全遮盖" ),
            [RedactionMode.BlackOut] = transform( "涂黑" ),
            [RedactionMode.Blur] = transform( "模糊 · 仅视觉效果" ),
            [RedactionMode.Pixelate] = transform( "像素化 · 仅视觉效果" )
        }.ToFrozenDictionary( );
}
