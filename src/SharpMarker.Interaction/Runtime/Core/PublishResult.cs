namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>
/// What a publication did with its candidate, the one answer a refusal gives its caller: put it in place, refused it as new content over
/// the page's shape limit, or refused it as breaking the rules every published session keeps.
/// </summary>
internal enum PublishResult
{
    Published,
    ShapeLimit,
    Invalid
}
