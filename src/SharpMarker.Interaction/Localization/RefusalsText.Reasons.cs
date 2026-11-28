using SharpMarker.Interaction.Commands;
namespace SharpMarker.Interaction.Localization;

public abstract partial class RefusalsText
{
    public abstract IReadOnlyDictionary<RefusalReason, string> Reasons { get; }
}

public sealed partial class EnglishRefusalsText
{
    public override IReadOnlyDictionary<RefusalReason, string> Reasons { get; }
}
