using SharpMarker.Config;

namespace SharpMarker.App;

internal static class ConfiguratorLaunchArguments
{
    internal static string[] For( string path, string? section, string? search = null, ConfiguratorFieldTarget? field = null )
    {
        if ( section is not null && !ConfiguratorSections.IsValid( section ) )
        {
            throw new ArgumentException( "Unknown Settings section.", nameof( section ) );
        }

        List<string> arguments = [ConfiguratorProfileNames.OwnerPipeArgument, CliOptions.Config, path];
        if ( section is not null )
        {
            arguments.AddRange( [ConfiguratorProfileNames.SectionArgument, section] );
        }

        if ( search is not null )
        {
            arguments.AddRange( [CliOptions.Search, search] );
        }

        if ( field is { } target )
        {
            arguments.AddRange( [ConfiguratorFieldNames.Argument, target.ToString( )] );
        }

        return [.. arguments];
    }
}
