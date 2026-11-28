using SharpMarker.Config;
using SharpMarker.Diagnostics;

namespace SharpMarker.DesktopPreview;

internal sealed record PreviewSmokeOptions( string Phase, string Profile, string Output )
{
    internal static PreviewSmokeOptions Parse( string[] args, string home )
    {
        var values = new Dictionary<string, string>( StringComparer.Ordinal );
        for ( var index = 0; index < args.Length; index++ )
        {
            var option = args[index];
            if ( option == MacPreviewProtocol.SoftwareOption )
            {
                continue;
            }

            if ( option is not (MacSmokeProtocol.Option or MacSmokeProtocol.ProfileOption or MacSmokeProtocol.OutputOption) ||
                 ++index >= args.Length || !values.TryAdd( option, args[index] ) )
            {
                throw new ArgumentException( "Smoke requires a phase, --profile and --output; only --software may be added." );
            }
        }

        if ( values.Count != RequiredValues )
        {
            throw new ArgumentException( "Smoke requires explicit profile and output paths." );
        }

        var phase = values[MacSmokeProtocol.Option];
        _ = MacSmokeProtocol.PhaseSteps( phase );
        var profile = Path.GetFullPath( values[MacSmokeProtocol.ProfileOption] );
        var output = Path.GetFullPath( values[MacSmokeProtocol.OutputOption] );
        var root = Path.GetDirectoryName( profile );
        if ( root is null || !Path.IsPathFullyQualified( home ) ||
             profile != Path.Combine( root, MacSmokeProtocol.ProfileDirectory ) || output != Path.Combine( root, MacSmokeProtocol.ArtifactDirectory ) ||
             Path.GetFullPath( home ) != Path.Combine( root, MacSmokeProtocol.HomeDirectory ) )
        {
            throw new ArgumentException( "Smoke paths must share an isolated root: home, profile and artifacts." );
        }

        return new( phase, profile, output );
    }

    private const int RequiredValues = 3;

}
