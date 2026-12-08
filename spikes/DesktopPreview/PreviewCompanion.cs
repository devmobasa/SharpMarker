using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.Services.Images;
using SharpMarker.Services.Processes;

namespace SharpMarker.DesktopPreview;

/// <summary>The existing companion protocol, with every store rooted in the preview profile.</summary>
internal sealed class PreviewCompanion( string profile, string? directory = null,
    Func<HelperCommand, CompanionKind, CancellationToken, Task<CompanionResult>>? run = null,
    Func<string, CancellationToken, Task>? keepText = null,
    Func<Stream, CancellationToken, Task>? monitorFeed = null )
{
    internal async Task<OperationCompletion> RunAsync( OperationRequest request, string language, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );

        var code = directory ?? Path.Combine( AppContext.BaseDirectory, ConfiguratorProfileNames.CompanionDirectory );
        var filename = ConfiguratorProfileNames.BundledExecutable + (OperatingSystem.IsWindows( ) ? ".exe" : "");
        var executable = Path.Combine( code, filename );
        if ( !File.Exists( executable ) )
        {
            var missing = request is LaunchAbout ? WorkerNoticeId.AboutCompanionMissing : WorkerNoticeId.SettingsCompanionMissing;

            return request.Fail( missing );
        }

        var kind = request is LaunchAbout ? CompanionKind.About : CompanionKind.Settings;
        var command = new HelperCommand( executable, Arguments( request, language ) );
        var runner = run ?? RunProcessAsync;
        var result = await runner( command, kind, stop );

        stop.ThrowIfCancellationRequested( );

        if ( result.Failure is { } failure )
        {
            return request.Fail( failure );
        }

        if ( request is LaunchAbout && result.ClipboardText is { } text && keepText is not null )
        {
            await keepText( text, stop );
        }

        var notice = kind == CompanionKind.About ? WorkerNoticeId.AboutClosed : WorkerNoticeId.SettingsClosed;

        return OperationCompletion<OperationMessage>.Noted( notice );
    }

    private string[] Arguments( OperationRequest request, string language )
    {
        List<string> arguments = [ConfiguratorProfileNames.Argument, Path.GetFullPath( profile ), ConfiguratorProfileNames.OwnerPipeArgument];
        if ( request is LaunchAbout )
        {
            var build = PreviewBuild.Version;
            arguments.AddRange( [ConfiguratorProfileNames.AboutArgument, ConfiguratorProfileNames.BuildArgument, build ?? BuildInfo.UnknownVersion] );
        }
        else if ( request is LaunchConfigurator settings )
        {
            if ( settings.Section is { } section )
            {
                arguments.AddRange( [ConfiguratorProfileNames.SectionArgument, section] );
            }

            if ( settings.Field is { } field )
            {
                arguments.AddRange( [ConfiguratorFieldNames.Argument, field.ToString( )] );
            }

            if ( settings.Search is { } search )
            {
                arguments.AddRange( [ConfiguratorProfileNames.SearchArgument, search] );
            }
        }
        else
        {
            throw new ArgumentException( "Unknown companion request.", nameof( request ) );
        }

        arguments.AddRange( [UiLanguageNames.Argument, language] );

        return [.. arguments];
    }

    private Task<CompanionResult> RunProcessAsync( HelperCommand command, CompanionKind kind, CancellationToken stop ) =>
        new ConfiguratorRunner( kind, feed: monitorFeed, runner: new PreviewProcessRunner( ),
            childLifetime: OperatingSystem.IsWindows( ) ? ChildLifetime.Owned : null ).RunAsync( command, stop );
}
