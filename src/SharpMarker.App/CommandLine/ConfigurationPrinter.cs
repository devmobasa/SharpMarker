using SharpMarker.Config;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.App;

/// <summary>
/// <c>--print-config</c>: the configuration a launch with the same <c>--config</c> would use.
/// It reads only; it never connects to a display, takes the profile lock or creates state.
/// </summary>
internal static class ConfigurationPrinter
{
    /// <returns>0 for a clean configuration; 1 when any issue was reported.</returns>
    internal static async Task<int> PrintAsync( AppPaths paths, string? customPath, TextWriter output, TextWriter errors )
    {
        var loaded = await new ConfigurationStore( paths, customPath )
            .LoadAsync( )
            .ConfigureAwait( false );

        // Standard output stays one JSON document; the source and issues go to standard error.
        errors.WriteLine( "# Source: " + (loaded.ReadPath ?? "built-in defaults") );
        foreach ( var issue in loaded.Issues )
        {
            errors.WriteLine( Describe( issue ) );
        }

        output.WriteLine( ConfigurationStore.Format( loaded.Config ) );

        return loaded.Issues.IsEmpty ? 0 : 1;
    }

    private static string Describe( ConfigIssue issue )
    {
        if ( issue.Key is null )
        {
            return "Configuration not read: " + issue.Path + ": " + issue.Error + ConfigTokens.StorageNames.CurrentDirectory;
        }

        return "Configuration issue: " + issue.Error + " at " + issue.Key + " in " + issue.Path + ConfigTokens.StorageNames.CurrentDirectory;
    }
}
