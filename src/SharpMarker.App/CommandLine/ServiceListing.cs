using SharpMarker.Services.Integration;

namespace SharpMarker.App;

internal sealed record ServiceListing( string ServiceFile, string Load, string Enabled, string Active, string DesktopEntry )
{
    public int Version => CliOutput.Version;

    internal static void Print( SetupResult result, bool json, TextWriter output )
    {
        if ( !json )
        {
            output.WriteLine( SetupDiagnostics.FormatInvariant( result ) );

            return;
        }

        var service = result.Service!;
        var report = new ServiceListing( CliOutput.Token( result.ServiceFile ), service.Load, service.Enabled, service.Active,
            CliOutput.Token( result.DesktopFile ) );

        CliOutput.Write( output, report, context => context.ServiceListing );
    }
}
