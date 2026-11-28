using System.Collections.Frozen;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Localization;

public abstract partial class StyleNoticesText
{
    public abstract IReadOnlyDictionary<ArrowStyle, string> ArrowStyles { get; }

    public abstract IReadOnlyDictionary<RedactionMode, string> RedactionModes { get; }
}

public sealed partial class EnglishStyleNoticesText
{
    public override IReadOnlyDictionary<ArrowStyle, string> ArrowStyles { get; }

    public override IReadOnlyDictionary<RedactionMode, string> RedactionModes { get; }

    private static FrozenDictionary<ArrowStyle, string> BuildArrowStyles( Func<string, string> transform ) => Enum
        .GetValues<ArrowStyle>( )
        .ToFrozenDictionary( style => style, style => ArrowCaption( style, transform ) );

    private static string ArrowCaption( ArrowStyle style, Func<string, string> transform )
    {
        var value = DrawingChoices.ArrowStyleValue( style );
        var choice = DrawingChoices.ArrowStyles.Single( item => item.Value == value );

        return transform( choice.Caption );
    }

    private static FrozenDictionary<RedactionMode, string> BuildRedactionModes( Func<string, string> transform ) => Enum
        .GetValues<RedactionMode>( )
        .ToFrozenDictionary( mode => mode, mode => RedactionCaption( mode, transform ) );

    private static string RedactionCaption( RedactionMode mode, Func<string, string> transform )
    {
        var value = DrawingChoices.RedactionModeValue( mode );
        var choice = DrawingChoices.RedactionModes.Single( item => item.Value == value );

        return transform( choice.Caption );
    }
}
