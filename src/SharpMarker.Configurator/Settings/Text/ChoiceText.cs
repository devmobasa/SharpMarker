using System.Collections.Frozen;

namespace SharpMarker.Configurator;

public abstract class ChoiceText
{
    public abstract IReadOnlyDictionary<string, string> Values { get; }

    public abstract IReadOnlyDictionary<string, string> Formats { get; }
}

public sealed partial class EnglishChoiceText : ChoiceText
{
    public EnglishChoiceText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;

        Values = Captions
            .Select( pair => KeyValuePair.Create( pair.Key, transform( pair.Value ) ) )
            .Concat( new EnglishTouchSettingsText( transform ).Choices )
            .Concat( new EnglishMessageSettingsText( transform ).Choices )
            .ToFrozenDictionary( StringComparer.Ordinal );

        Formats = FormatCaptions.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ), StringComparer.Ordinal );
    }

    public override IReadOnlyDictionary<string, string> Values { get; }

    public override IReadOnlyDictionary<string, string> Formats { get; }

    private static readonly IReadOnlyDictionary<string, string> FormatCaptions = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        ["png"] = "PNG",
        ["jpg"] = "JPG",
        ["jpeg"] = "JPEG"
    };
}
