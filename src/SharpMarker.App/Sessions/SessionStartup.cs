using Microsoft.Extensions.Logging;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Services;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

/// <summary>
/// The session a launch begins with: the one saved at <paramref name="Home"/>, or a new one named after it with the date, when the settings do
/// not restore it or it does not open. The new one is kept beside the named sessions, so the saved drawing is neither shown nor changed and
/// stays one step away.
/// </summary>
internal sealed record SessionStartup( LoadResult Restored, SessionHome Home, bool StartsNew )
{
    /// <summary>What reading the saved session gave when it does not open; the launch then begins with a new one.</summary>
    internal LoadResult? Unopened { get; private init; }

    /// <summary>Opens the launch's session before the owner loop exists. A new session touches no file until it is drawn in.</summary>
    /// <exception cref="InvalidOperationException">Another running Wayscriber holds the session.</exception>
    internal static SessionStartup Open( SessionPersistence persistence, SessionConfig config, LaunchOptions options, AppPaths paths, TimeProvider time,
        ILogger logger )
    {
        var named = options.Session is not null;
        if ( config.RestoreOnStart || named && !SessionNames.IsSaved( persistence.ActivePath ) )
        {
            var restored = Restore( persistence, config );
            var home = new SessionHome( persistence.ActivePath, named, options.NamedSession );
            if ( restored.Error is null or LoadError.NotFound )
            {
                return new( restored, home, StartsNew: false );
            }

            logger.LogError( restored.Failure?.Exception, "Cannot open session {Path}: {Reason}. It stays as it is; starting a new session.", home.Path,
                SessionDiagnosticText.Describe( restored ) );

            return StartNew( persistence, home, paths, time ) with { Unopened = restored };
        }

        var saved = new SessionHome( SessionStore.ResolvePath( persistence.ActivePath ), named, Catalogued: true );

        return StartNew( persistence, saved, paths, time );
    }

    /// <summary>Keeps the saved drawing among the recent sessions, where a launch that did not restore it can find it; the file is only read.</summary>
    internal void ListHome( SessionCatalogue catalogue )
    {
        if ( StartsNew )
        {
            catalogue.RecordFile( Home.Path );
        }
    }

    /// <summary>A session whose folder cannot be read or locked counts as one that does not open.</summary>
    private static LoadResult Restore( SessionPersistence persistence, SessionConfig config )
    {
        try
        {
            return SessionCoordinator.Restore( persistence, config );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return new( null, LoadError.Io ) { Failure = StorageFailure.From( persistence.ActivePath, error ) };
        }
    }

    private static SessionStartup StartNew( SessionPersistence persistence, SessionHome home, AppPaths paths, TimeProvider time )
    {
        var directory = NativeFiles.ResolvePath( paths.SessionsDirectory );
        var suffix = $" {SessionNames.Dated( time.GetLocalNow( ) )}";
        persistence.StartNew( SessionNames.FreePath( directory, Path.GetFileNameWithoutExtension( home.Path ), suffix ) );

        return new( new( null, LoadError.NotFound ), home, StartsNew: true );
    }
}
