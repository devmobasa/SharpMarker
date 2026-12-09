using SharpMarker.Services.Integration;

namespace SharpMarker.App;

internal sealed partial record LaunchOptions
{
    /// <summary><c>--doctor</c>: print the diagnostics report and exit 0; no overlay, lock or user state is involved.</summary>
    internal bool Doctor { get; init; }

    /// <summary><c>--json</c>: Print the selected report or control reply as JSON.</summary>
    internal bool Json { get; init; }

    /// <summary>The doctor report stands alone except for <c>--json</c>.</summary>
    private void ValidateDoctor( bool overlayOptions )
    {
        if ( Doctor && HasOtherThanDoctor( overlayOptions ) )
        {
            throw new ArgumentException( "--doctor can be combined only with --json." );
        }
    }

    private void ValidateJson( )
    {
        var supportsJson = Doctor || Status || ListCommands || ListLanguages || PrintKeymap || Captures || SessionAction == SessionCommand.Info ||
                           Setup == SetupAction.Status ||
                           Control is not null || RemoteCommand is not null || Question is not null;
        if ( Json && (!supportsJson || Help || Version) )
        {
            throw new ArgumentException( CliText.For( Language ).Captions[CliCaption.JsonRequiresCommand] );
        }
    }

    private bool HasOtherThanDoctor( bool overlayOptions ) =>
        overlayOptions ||
        Control is not null ||
        Config is not null ||
        PrintConfig ||
        About ||
        CheckUpdate ||
        Help ||
        Version ||
        PrintBinds is not null ||
        Setup is not null ||
        ListCommands ||
        ListLanguages ||
        Frozen;
}
