using System.Collections.Frozen;

namespace SharpMarker.Configurator;

/// <summary>Simplified Chinese captions for stable configuration choice values and image formats.</summary>
public sealed partial class SimplifiedChineseChoiceText : ChoiceText
{
    public SimplifiedChineseChoiceText( )
    {
        Values = Captions
            .Concat( new SimplifiedChineseTouchSettingsText( ).Choices )
            .Concat( new SimplifiedChineseMessageSettingsText( ).Choices )
            .ToFrozenDictionary( StringComparer.Ordinal );

        Formats = FormatCaptions.ToFrozenDictionary( StringComparer.Ordinal );
    }

    public override IReadOnlyDictionary<string, string> Values { get; }

    public override IReadOnlyDictionary<string, string> Formats { get; }

    // Image format acronyms remain verbatim, as required by the glossary.
    private static readonly IReadOnlyDictionary<string, string> FormatCaptions = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        ["png"] = "PNG",
        ["jpg"] = "JPG",
        ["jpeg"] = "JPEG"
    };
}
