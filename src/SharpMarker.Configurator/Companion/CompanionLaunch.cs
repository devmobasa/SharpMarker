using System.Reflection;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>What one companion process does, chosen from its exact argument list. Any other list is a usage error.</summary>
internal abstract record CompanionLaunch
{
    internal string? Language { get; init; }

    internal string? ProfileDirectory { get; init; }

    internal AppPaths Paths => ProfileDirectory is { } root ? AppPaths.ForProfile( root ) : new AppPaths( );

    internal bool IsMissingMacProfile( bool macOS ) => macOS && this is (Editor or About) && ProfileDirectory is null;

    /// <summary>The usage line, which names Settings by the command Linux installs and the Windows and macOS bundles run.</summary>
    internal const string Usage =
        $"Usage: {ConfiguratorProfileNames.BundledExecutable} [--profile DIRECTORY | --config PATH] [--section SECTION] [--field SECTION.KEY]" +
        " [--search TEXT] | --about | --pick-png | --pick-session | --version";

    private CompanionLaunch( )
    {
    }

    /// <summary>The companion's own build snapshot, which shares the overlay's product version.</summary>
    internal static string? OwnBuild => typeof( CompanionLaunch ).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>( )?.InformationalVersion;

    /// <summary>The fallback file dialog for images or sessions; always bound to its owner's pipe.</summary>
    internal sealed record Picker( bool Session ) : CompanionLaunch;

    /// <summary>
    /// The Settings editor, standalone or bound to the overlay that opened it. Its configuration path is resolved: an overlay hands over the
    /// path it resolved, which is kept as it is, and a standalone launch's typed path is expanded once, where it is read.
    /// </summary>
    internal sealed record Editor( string? ConfigPath, bool OwnerPipe, string? Section = null, string? Search = null,
        ConfiguratorFieldTarget? Field = null ) : CompanionLaunch;

    /// <summary>
    /// The About window. Startup reads configuration only to resolve language and creates no files. The overlay carries its build snapshot,
    /// which wins over this executable's metadata; a standalone launch reports this executable.
    /// </summary>
    internal sealed record About( BuildInfo Build, bool OwnerPipe ) : CompanionLaunch
    {
        /// <summary>The newer release the owner's update check found, which the window offers; only an owner passes one.</summary>
        internal AboutUpdate? Update { get; init; }
    }

    internal sealed record PrintVersion : CompanionLaunch;

    internal sealed record Invalid : CompanionLaunch;

    internal static CompanionLaunch Parse( IReadOnlyList<string> arguments, string? ownBuild )
    {
        var index = arguments
            .ToList( )
            .IndexOf( ConfiguratorProfileNames.Argument );
        if ( index < 0 )
        {
            return ParseLanguage( arguments, ownBuild );
        }

        if ( index + 1 >= arguments.Count || !Path.IsPathFullyQualified( arguments[index + 1] ) )
        {
            return new Invalid( );
        }

        var root = arguments[index + 1];

        var rest = arguments
            .Take( index )
            .Concat( arguments.Skip( index + 2 ) )
            .ToArray( );
        if ( rest.Contains( ConfiguratorProfileNames.Argument ) || rest.Contains( LocalNames.Config ) )
        {
            return new Invalid( );
        }

        // The existing editor grammar requires an explicit config for owner-bound launches.
        if ( !rest.Contains( LocalNames.About ) )
        {
            rest = ProfileEditorArguments( root, rest );
        }

        var launch = ParseLanguage( rest, ownBuild );
        if ( launch is not (Editor or About) )
        {
            return new Invalid( );
        }

        return launch with { ProfileDirectory = root };
    }

    private static string[] ProfileEditorArguments( string root, string[] arguments )
    {
        var path = AppPaths.ForProfile( root ).Config;
        if ( arguments is [LocalNames.OwnerPipe, ..] )
        {
            return [LocalNames.OwnerPipe, LocalNames.Config, path, .. arguments.Skip( 1 )];
        }

        return [LocalNames.Config, path, .. arguments];
    }

    private static CompanionLaunch ParseLanguage( IReadOnlyList<string> arguments, string? ownBuild )
    {
        var original = ParseWithoutLanguage( arguments, ownBuild );
        if ( original is not Invalid )
        {
            return original;
        }

        if ( arguments.Count < 2 || arguments[^2] != UiLanguageNames.Argument || !UiLanguages.Shipped.Contains( arguments[^1] ) )
        {
            return new Invalid( );
        }

        var rest = arguments.Take( arguments.Count - 2 ).ToArray( );
        var launch = ParseWithoutLanguage( rest, ownBuild );

        return launch with { Language = arguments[^1] };
    }

    private static CompanionLaunch ParseWithoutLanguage( IReadOnlyList<string> arguments, string? ownBuild )
    {
        var fieldIndex = arguments.ToList( ).IndexOf( ConfiguratorFieldNames.Argument );
        if ( fieldIndex >= 0 )
        {
            return ParseField( arguments, fieldIndex, ownBuild );
        }

        var search = arguments.ToList( ).IndexOf( LocalNames.Search );
        if ( search < 0 )
        {
            return ParseForm( arguments, ownBuild );
        }

        return ParseSearch( arguments, search, ownBuild );
    }

    private static CompanionLaunch ParseField( IReadOnlyList<string> arguments, int index, string? ownBuild )
    {
        if ( index + 1 >= arguments.Count )
        {
            return new Invalid( );
        }

        var field = ConfiguratorFieldTarget.Parse( arguments[index + 1] );
        if ( field is null )
        {
            return new Invalid( );
        }

        var rest = arguments.Take( index ).Concat( arguments.Skip( index + 2 ) ).ToArray( );
        if ( rest.Contains( ConfiguratorFieldNames.Argument ) || ParseWithoutLanguage( rest, ownBuild ) is not Editor editor ||
             editor.Search is not null || (editor.Section is not null && editor.Section != field.Section) )
        {
            return new Invalid( );
        }

        return editor with { Section = field.Section, Field = field };
    }

    /// <summary>An editor launch that also carries a search: the pair is taken out, and what remains must be an editor form.</summary>
    private static CompanionLaunch ParseSearch( IReadOnlyList<string> arguments, int index, string? ownBuild )
    {
        if ( index + 1 >= arguments.Count || string.IsNullOrWhiteSpace( arguments[index + 1] ) )
        {
            return new Invalid( );
        }

        var rest = arguments
            .Take( index )
            .Concat( arguments.Skip( index + 2 ) )
            .ToArray( );

        if ( ParseForm( rest, ownBuild ) is Editor editor )
        {
            return editor with { Search = arguments[index + 1] };
        }

        return new Invalid( );
    }

    private static CompanionLaunch ParseForm( IReadOnlyList<string> arguments, string? ownBuild ) => arguments switch
    {
        [LocalNames.PickPng] => new Picker( false ),
        [LocalNames.PickSession] => new Picker( true ),
        [LocalNames.Version] => new PrintVersion( ),
        [] => new Editor( null, false ),
        [LocalNames.Config, var path] => new Editor( Standalone( path ), false ),
        [LocalNames.OwnerPipe, LocalNames.Config, var path] => new Editor( path, true ),
        [LocalNames.Section, var section] when ConfiguratorSections.IsValid( section ) => new Editor( null, false, section ),
        [LocalNames.Config, var path, LocalNames.Section, var section] when ConfiguratorSections.IsValid( section ) =>
            new Editor( Standalone( path ), false, section ),
        [LocalNames.OwnerPipe, LocalNames.Config, var path, LocalNames.Section, var section] when ConfiguratorSections.IsValid( section ) =>
            new Editor( path, true, section ),
        [LocalNames.About] => new About( BuildInfo.Parse( ownBuild ), false ),
        [LocalNames.OwnerPipe, LocalNames.About, LocalNames.AppBuild, var build] => new About( BuildInfo.Parse( build ), true ),
        [LocalNames.OwnerPipe, LocalNames.About, LocalNames.AppBuild, var build, AboutUpdateNames.Argument, var version, var page]
            when AboutUpdate.Parse( version, page ) is { } update => new About( BuildInfo.Parse( build ), true ) { Update = update },
        _ => new Invalid( )
    };

    /// <summary>
    /// A path typed for a standalone launch: its variables and a leading <c>~</c> expand, as every configured path's do. A relative path stays
    /// relative, and the store resolves it against the working directory, as before.
    /// </summary>
    private static string Standalone( string path ) => ConfigPaths.ExpandText( path );
}

file static class LocalNames
{
    internal const string About = ConfiguratorProfileNames.AboutArgument;

    internal const string AppBuild = ConfiguratorProfileNames.BuildArgument;

    internal const string Config = "--config";

    internal const string OwnerPipe = ConfiguratorProfileNames.OwnerPipeArgument;

    internal const string PickPng = "--pick-png";

    internal const string PickSession = "--pick-session";

    internal const string Version = "--version";

    internal const string Search = "--search";

    internal const string Section = ConfiguratorProfileNames.SectionArgument;
}
