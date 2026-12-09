using SharpMarker.Config;

namespace SharpMarker.Tooling;

/// <summary>
/// Signing a release with a Developer ID, notarizing and stapling it, and checking the archive's extracted copy. The Skia and HarfBuzz
/// libraries arrive signed by Microsoft; a release checks that signature, then signs them with its own identity like every other file, so
/// the hardened runtime's library validation loads them without an exception.
/// </summary>
public static partial class MacPreviewBundle
{
    private static async Task SignForRelease( string root, string app, MacSigning signing )
    {
        var code = Path.Combine( app, MacBundleNames.Contents, MacBundleNames.Code );
        var main = MacBundleNames.ExecutableIn( app );
        var nested = new List<MacCode>( );
        foreach ( var file in Directory.EnumerateFiles( code, "*", SearchOption.AllDirectories ).Where( IsMachO ) )
        {
            await RequireArm64( root, file )
                .ConfigureAwait( false );

            if ( IsVendorSigned( file ) )
            {
                await RequireVendorSignature( root, file )
                    .ConfigureAwait( false );
            }

            if ( file != main )
            {
                nested.Add( new MacCode( file, MacSigning.IsExecutable( file ) ) );
            }
        }

        RequireNativeLibraries( code );
        foreach ( var arguments in signing.Plan( app, nested, Path.Combine( root, MacSigning.EntitlementsPath ) ) )
        {
            await Run( root, Codesign, arguments )
                .ConfigureAwait( false );
        }

        await Run( root, Codesign, "--display", "--entitlements", "-", "--xml", main )
            .ConfigureAwait( false );
    }

    /// <summary>Submits the signed app to Apple's notary service, waits for the verdict and staples the ticket to the app.</summary>
    private static async Task Notarize( string root, string output, string app, MacSigning signing )
    {
        var submission = Path.Combine( output, NotarizationArchive );
        await Run( root, Ditto, "-c", "-k", "--keepParent", app, submission )
            .ConfigureAwait( false );

        var answer = await Capture( root, Xcrun, signing.Submit( submission ) )
            .ConfigureAwait( false );

        var (id, status) = MacSigning.Verdict( answer.StandardOutput );
        if ( answer.ExitCode != 0 || status != MacSigning.Accepted )
        {
            if ( id.Length > 0 )
            {
                await Capture( root, Xcrun, signing.Log( id ) )
                    .ConfigureAwait( false );
            }

            throw new InvalidOperationException( $"Apple did not accept the notarization submission {id}: {status} (exit {answer.ExitCode}). " +
                                                 "notarytool's output and log are above." );
        }

        File.Delete( submission );
        await Run( root, Xcrun, "stapler", "staple", app )
            .ConfigureAwait( false );
        await Run( root, Xcrun, "stapler", "validate", app )
            .ConfigureAwait( false );
    }

    /// <summary>
    /// The archive's extracted copy: Gatekeeper accepts a notarized app with its stapled ticket, and both executables start and report
    /// this release, which also exercises the .NET runtime under the signature's entitlements.
    /// </summary>
    private static async Task CheckExtracted( string root, string app, string version, MacSigning signing )
    {
        if ( signing.IsNotarized )
        {
            await Run( root, Xcrun, "stapler", "validate", app )
                .ConfigureAwait( false );
            await Run( root, Spctl, "--assess", "--type", "execute", "--verbose=4", app )
                .ConfigureAwait( false );
        }

        var main = MacBundleNames.ExecutableIn( app );
        var help = await Run( root, main, HelpOption )
            .ConfigureAwait( false );
        var companion = Path.Combine( app, MacBundleNames.Contents, MacBundleNames.Code, ConfiguratorProfileNames.CompanionDirectory,
            ConfiguratorProfileNames.BundledExecutable );
        var reported = await Run( root, companion, CliOptions.Version )
            .ConfigureAwait( false );

        if ( !help.StandardOutput.Contains( BuildInfo.ProductName, StringComparison.Ordinal ) ||
             !reported.StandardOutput.StartsWith( version, StringComparison.Ordinal ) )
        {
            throw new InvalidDataException( $"The extracted app did not report {BuildInfo.ProductName} {version}: " +
                                            $"{help.StandardOutput.Trim( )} / {reported.StandardOutput.Trim( )}" );
        }

        await CheckCommandVersions( root, main, version )
            .ConfigureAwait( false );
    }

    private static async Task CheckCommandVersions( string root, string executable, string version )
    {
        using var folder = new TemporaryDirectory( );
        var link = Path.Combine( folder.Root, SharpMarker.Config.ProtocolNames.AppId );
        File.CreateSymbolicLink( link, executable );

        foreach ( var option in new[] { CommandLineNames.Version, CommandLineNames.VersionShort } )
        {
            var reported = await Run( root, link, option )
                .ConfigureAwait( false );
            var actual = reported.StandardOutput.Trim( );
            if ( actual != version )
            {
                throw new InvalidDataException( $"The extracted app reported '{actual}' for {option}. Expected '{version}'." );
            }
        }
    }

    private const string NotarizationArchive = "notarization.zip";

    private const string HelpOption = "--help";

    private const string Xcrun = "/usr/bin/xcrun";

    private const string Spctl = "/usr/sbin/spctl";
}
