using SharpMarker.Config;

namespace SharpMarker.Tooling;

public static partial class MacPreviewBundle
{
    private static void StageCompanion( string publish, string code, string resources )
    {
        var licenses = Path.Combine( publish, LicensesDirectory );
        if ( !Directory.Exists( publish ) || Directory.EnumerateDirectories( publish ).Any( directory => directory != licenses ) )
        {
            throw new InvalidOperationException( "The Configurator publish may contain only flat code and a licenses directory." );
        }

        var companionCode = Path.Combine( code, ConfiguratorProfileNames.CompanionDirectory );
        var companionResources = Path.Combine( resources, ConfiguratorProfileNames.CompanionDirectory );
        Directory.CreateDirectory( companionCode );
        Directory.CreateDirectory( companionResources );
        foreach ( var file in Directory.EnumerateFiles( publish ) )
        {
            var destination = IsMachO( file ) ? companionCode : companionResources;
            File.Copy( file, Path.Combine( destination, BundledName( Path.GetFileName( file ) ) ) );
        }

        if ( !File.Exists( Path.Combine( companionCode, ConfiguratorProfileNames.BundledExecutable ) ) )
        {
            throw new InvalidOperationException( "The Mac bundle is missing its Configurator executable." );
        }

        StageCompanionLicenses( licenses, companionResources );
    }

    /// <summary>The Configurator's executable takes the name Activity Monitor shows; its other files keep theirs.</summary>
    private static string BundledName( string name ) =>
        name == ConfiguratorProfileNames.Executable ? ConfiguratorProfileNames.BundledExecutable : name;

    private static void StageCompanionLicenses( string source, string resources )
    {
        if ( !Directory.Exists( source ) )
        {
            return;
        }

        if ( Directory.EnumerateDirectories( source ).Any( ) )
        {
            throw new InvalidOperationException( "Unexpected nested Configurator license directory." );
        }

        var destination = Path.Combine( resources, LicensesDirectory );
        Directory.CreateDirectory( destination );
        foreach ( var file in Directory.EnumerateFiles( source ) )
        {
            if ( IsMachO( file ) )
            {
                throw new InvalidOperationException( "Native code cannot be staged as a Configurator license." );
            }

            File.Copy( file, Path.Combine( destination, Path.GetFileName( file ) ) );
        }
    }
}
