using SharpMarker.Config;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Configurator.Model;

/// <summary>
/// The Windows preview's check of a new session location before a save writes it: the draft's file must be one the preview admits and can
/// write, and no other instance may hold it. A saved location that no longer resolves does not stop a valid replacement.
/// </summary>
internal static class WindowsSessionLocation
{
    /// <summary>
    /// Checks the draft's session location off the UI thread when it differs from the saved one; the task throws what stops it.
    /// <paramref name="ownerSession"/> is the session file the preview that opened Settings holds as the save starts, as its newest report on
    /// the owner pipe names it, and <paramref name="requireAvailable"/> the check <see cref="Validate"/> makes.
    /// </summary>
    internal static Task ValidateAsync( ConfigurationDocument document, string? ownerSession = null, Action<string, bool>? requireAvailable = null )
    {
        var draft = document.Config.Session.Path;
        var saved = document.SavedConfig.Session.Path;
        if ( string.Equals( draft, saved, StringComparison.Ordinal ) )
        {
            return Task.CompletedTask;
        }

        var paths = AppPaths.ForProfile( Path.GetDirectoryName( document.WritePath )! );
        return Task.Run( ( ) => Validate( paths, draft, saved, ownerSession, requireAvailable ) );
    }

    /// <summary>
    /// Admits the draft's location in the profile of <paramref name="paths"/> and checks that it is free with
    /// <paramref name="requireAvailable"/>, Windows' own check unless a test gives another. Its live lease is checked only when it is another
    /// file than the one the saved location resolves to and than <paramref name="ownerSession"/>: the running preview keeps the live lease
    /// of the file it started with until it quits, and that lease is its own, not another instance's.
    /// </summary>
    internal static void Validate( AppPaths paths, string? draft, string? saved, string? ownerSession = null,
        Action<string, bool>? requireAvailable = null )
    {
        var effective = WindowsSessionPath.Resolve( paths, draft );
        string? previous = null;
        try
        {
            previous = WindowsSessionPath.Resolve( paths, saved );
        }
        catch ( Exception error ) when ( error is ArgumentException or IOException or UnauthorizedAccessException )
        {
            // A broken prior destination must not prevent setting a valid replacement.
        }

        var held = SessionStore.PathComparer.Equals( effective, previous ) || SessionStore.PathComparer.Equals( effective, ownerSession );
        (requireAvailable ?? WindowsSessionPath.RequireAvailable)( effective, !held );
    }
}
