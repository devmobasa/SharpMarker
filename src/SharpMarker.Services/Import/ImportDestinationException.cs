namespace SharpMarker.Services.Import;

/// <summary>
/// An import refused before it reads anything, because a file or folder it would write to is not safe to write. The message holds no path, as
/// it can reach a log. The command that ran the import shows both paths.
/// </summary>
public sealed class ImportDestinationException( string destination, string other, bool isLink )
    : ArgumentException( "The import destination is reached through a link or overlaps the source." )
{
    public string Destination { get; } = destination;

    /// <summary>Where the link leads, or the source the destination overlaps.</summary>
    public string Other { get; } = other;

    public bool IsLink { get; } = isLink;
}
