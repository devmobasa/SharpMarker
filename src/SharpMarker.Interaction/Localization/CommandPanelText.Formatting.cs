using SharpMarker.Domain;

namespace SharpMarker.Interaction.Localization;

public enum TextFormattingKey
{
    Light, Regular, Medium, Semibold, Bold, Black, Title, Keys, Action, WholeBox
}

public abstract partial class CommandPanelText
{
    public IReadOnlyDictionary<TextFormattingKey, string> Formatting { get; }
}

internal static class TextWeightLabels
{
    internal static string WeightName( this CommandPanelText text, int weight )
    {
        var key = WeightKey( weight );

        return text.Formatting[key];
    }

    private static TextFormattingKey WeightKey( int weight )
    {
        switch ( weight )
        {
            case TextFormatting.Light:
                return TextFormattingKey.Light;
            case TextFormatting.Regular:
                return TextFormattingKey.Regular;
            case TextFormatting.Medium:
                return TextFormattingKey.Medium;
            case TextFormatting.Semibold:
                return TextFormattingKey.Semibold;
            case TextFormatting.Bold:
                return TextFormattingKey.Bold;
            case TextFormatting.Black:
                return TextFormattingKey.Black;
        }

        throw new ArgumentOutOfRangeException( nameof( weight ) );
    }
}
