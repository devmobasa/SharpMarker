namespace SharpMarker.Services.Capture;

/// <summary>
/// What a saved file is named after, for the {scene}, {board} and {page} of a file name template: what was saved, and the board and page
/// it is of. A screenshot of the desktop names the page shown.
/// </summary>
public sealed record CaptureName( string Scene, string Board = "", string Page = "" );
