namespace SharpMarker.Hosting;

/// <summary>The edit, in-place and confirmed versions of the session in use.</summary>
/// <param name="Edited">The version of the session in use; each edit makes a new one.</param>
/// <param name="InPlace">The newest version whose file is in place, also when the save reported an error after that.</param>
/// <param name="Confirmed">The newest version that a save confirmed.</param>
internal readonly record struct SessionVersions( long Edited, long InPlace, long Confirmed )
{
    internal bool IsConfirmed => Edited == Confirmed;

    internal bool IsInPlace => InPlace >= Edited;
}
