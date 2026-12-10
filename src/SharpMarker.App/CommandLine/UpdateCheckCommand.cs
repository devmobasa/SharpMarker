using SharpMarker.Config;
using SharpMarker.Services.Updates;

namespace SharpMarker.App;

/// <summary>The headless explicit check uses the same feed selection and settings as the daemon.</summary>
internal static class UpdateCheckCommand
{
    /// <param name="time">The clock the check is recorded at, which the program hands over.</param>
    internal static int Run( LaunchOptions options, TimeProvider time )
    {
        if ( ReleaseUpdateCheck.IsDisabled )
        {
            return 0;
        }

        var paths = new AppPaths( );
        var loaded = new ConfigurationStore( paths, options.Config ).Load( );
        if ( ReleaseUpdateCheck.HasInvalidConfiguration( loaded ) )
        {
            var text = CliText.For( options.Language );
            Console.Error.WriteLine( text.Captions[CliCaption.UpdateFailed] );
            Console.Error.WriteLine( text.Captions[CliCaption.CheckConfiguration] );

            return 1;
        }

        var build = BuildInfo.Parse( AppBuild.InformationalVersion );
        var checkout = UpdateCheck.RecordedCheckout( AppContext.BaseDirectory );
        var source = checkout is null ? null : new UpdateCheck( checkout, build.Revision );
        using var http = ReleaseFeedClient.CreateHttpClient( );
        var result = new ReleaseUpdateCheck( http, build.Version, loaded.Config.Daemon, source )
            .RunAsync( )
            .GetAwaiter( )
            .GetResult( );

        UpdateCheckRecord.Load( paths.UpdateCheckRecord ).Save( time.GetUtcNow( ), null );
        if ( result.Warning is not null )
        {
            Console.Error.WriteLine( result.Warning.Diagnostic );
        }

        Console.WriteLine( result.Feedback.Diagnostic );

        if ( result.Failed )
        {
            Console.Error.WriteLine( CliText.For( options.Language ).Captions[CliCaption.SeeDoctor] );
        }

        return result.Failed ? CliExit.Failed : CliExit.Done;
    }
}
