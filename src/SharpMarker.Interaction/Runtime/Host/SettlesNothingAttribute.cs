namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// Marks a public method of <see cref="InteractionController"/> that hands back nothing or an outcome and rightly does not settle. The reason
/// says what a reader can check in the method. An architecture test reads it. A method that neither settles nor carries it fails, and so does
/// one that carries it and settles.
/// </summary>
[AttributeUsage( AttributeTargets.Method )]
internal sealed class SettlesNothingAttribute( string reason ) : Attribute
{
    public string Reason { get; } = reason;
}
