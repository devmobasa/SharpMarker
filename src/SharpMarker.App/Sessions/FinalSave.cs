namespace SharpMarker.App;

/// <summary>How the final save at shutdown ended.</summary>
internal enum FinalSave
{
    /// <summary>The session file holds the latest edits, or saving is off.</summary>
    Saved,

    /// <summary>The session file does not, but a recovery copy does.</summary>
    Recovered,

    /// <summary>No file holds the edits made since the last good save.</summary>
    Lost
}
