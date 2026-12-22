using SharpMarker.Config;
using SharpMarker.Services.Import;

namespace SharpMarker.App;

internal static class WayscriberImportCommand
{
    internal static int Run( LaunchOptions options, AppPaths paths, string home, string? configHome, string? dataHome, TextWriter output )
    {
        var configured = new ConfigurationStore( paths ).Load( ).Config.Ui.Language;
        var environment = UiLanguageEnvironment.Read( Environment.GetEnvironmentVariable );
        var language = UiLanguages.Resolve( configured, environment with { Override = options.Language ?? environment.Override } );
        var text = WayscriberText.For( language.Language );
        try
        {
            var config = WayscriberSources.ConfigFile( home, configHome );
            var directories = WayscriberSources.Discover( home, configHome, dataHome );
            var report = WayscriberImport.Run( paths, config, directories, options.DryRun );
            WayscriberReport.Write( report, options, text, output, home );

            return report.Entries.Any( entry => entry.Disposition == ImportDisposition.Invalid ) ? 1 : 0;
        }
        catch ( ImportDestinationException error )
        {
            WayscriberReport.WriteRefusal( error, options.Verbose, text, output, home );

            return 1;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException )
        {
            output.WriteLine( text.Caption( WayscriberCaption.Failure ) );

            return 1;
        }
    }
}
