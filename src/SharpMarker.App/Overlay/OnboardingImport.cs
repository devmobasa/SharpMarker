using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services.Import;

namespace SharpMarker.App;

/// <summary>Previews the existing importer on the onboarding reader, without changing either profile.</summary>
internal static class OnboardingImport
{
    internal static TourImportPreview? Find( AppPaths paths, string home, string? configHome, string? dataHome )
    {
        var source = WayscriberSources.ConfigFile( home, configHome );
        if ( !File.Exists( source ) )
        {
            return null;
        }

        var command = $"{PathNames.Wayscriber} {CliOptions.ImportWayscriber}";
        try
        {
            var directories = WayscriberSources.Discover( home, configHome, dataHome );
            var result = WayscriberImport.Run( paths, source, directories, dryRun: true );
            var settings = result.Entries.Count( entry => entry.Area is ImportArea.Settings or ImportArea.Keybindings &&
                                                          entry.Disposition == ImportDisposition.Mapped );

            return new( settings, result.ImportedSessions, command, $"{command} {CliOptions.DryRun}" );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException )
        {
            return null;
        }
    }
}
