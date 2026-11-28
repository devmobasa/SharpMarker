using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Rendering;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Diagnostics;

/// <summary>Every file and folder Wayscriber owns in this profile: whether it exists, its size and when it last changed. Nothing is created.</summary>
public static class PathProbe
{
    public static ImmutableArray<DoctorPath> Read( AppPaths paths, AppConfig config, string home )
    {
        var session = config.Session.Path is { } configured ? ConfigPaths.Expand( configured, home ) : paths.DefaultSession;
        (DoctorPathId Id, string Path)[] owned =
        [
            (DoctorPathId.Config, paths.Config),
            (DoctorPathId.Styles, paths.Styles),
            (DoctorPathId.Ui, paths.Ui),
            (DoctorPathId.Session, session),
            (DoctorPathId.Sessions, paths.Catalogue),
            (DoctorPathId.SessionsFolder, paths.SessionsDirectory),
            (DoctorPathId.Onboarding, paths.Onboarding),
            (DoctorPathId.StateFolder, paths.StateDirectory),
            (DoctorPathId.Log, paths.Log),
            (DoctorPathId.UpdateCheck, paths.UpdateCheckRecord),
            (DoctorPathId.ServiceUnit, paths.ServiceUnit),
            (DoctorPathId.DesktopEntry, paths.DesktopEntry)
        ];

        return [.. owned.Select( entry => Inspect( entry.Id, entry.Path, home ) )];
    }

    private static DoctorPath Inspect( DoctorPathId id, string path, string home )
    {
        var shown = Shown( path, home );
        if ( Directory.Exists( path ) )
        {
            return new( id, shown, true, true, null, Modified( Directory.GetLastWriteTimeUtc( path ) ) );
        }

        if ( !File.Exists( path ) )
        {
            return new( id, shown, false, false, null, null );
        }

        var file = new FileInfo( path );

        return new( id, shown, true, false, file.Length, Modified( file.LastWriteTimeUtc ) );
    }

    private static DateTimeOffset Modified( DateTime utc ) => new( DateTime.SpecifyKind( utc, DateTimeKind.Utc ) );

    /// <summary>A path under the home directory is shown from <c>~</c>, so a pasted report does not carry the user name.</summary>
    public static string Shown( string path, string home )
    {
        if ( string.IsNullOrEmpty( home ) )
        {
            return path;
        }

        var root = Path.TrimEndingDirectorySeparator( home );
        if ( path == root )
        {
            return ConfigTokens.TokenNames.Tilde;
        }

        return path.StartsWith( root + Path.DirectorySeparatorChar, StringComparison.Ordinal ) ? ConfigTokens.TokenNames.Tilde + path[root.Length..] : path;
    }
}

/// <summary>The interface language in use, where it came from, and whether a font draws Chinese.</summary>
internal static class LanguageProbe
{
    internal static DoctorLanguage Read( string setting, UiLanguageEnvironment environment ) =>
        Read( setting, environment, InterfaceFontCoverage.ContainsGlyph, InterfaceFontCoverage.Family );

    internal static DoctorLanguage Read( string setting, UiLanguageEnvironment environment, Func<int, bool> containsGlyph, Func<int, string?> family )
    {
        var resolved = UiLanguages.Resolve( setting, environment );
        var font = InterfaceFontNotice.CoversChinese( containsGlyph ) ? family( InterfaceFontNotice.ChineseSample ) : null;
        var language = new DoctorLanguage( resolved.Language, setting, environment.Override is { Length: > 0 } value ? value : null, font );

        return language;
    }
}
