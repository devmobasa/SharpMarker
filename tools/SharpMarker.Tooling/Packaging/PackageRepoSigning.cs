using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SharpMarker.Tooling;

/// <summary>An isolated GPG home and RPM signing configuration used to sign release repositories and RPM packages.</summary>
internal sealed partial class PackageRepoSigning : IDisposable
{
    private readonly PackagingSecrets.PrivateTempDirectory _temp;

    private readonly string _gnupgHome;

    private readonly string _rpmHome;

    private readonly string _gpgPath;

    private readonly string _keyId;

    private readonly string? _passphrasePath;

    private readonly IReadOnlyDictionary<string, string> _environment;

    private PackageRepoSigning( PackagingSecrets.PrivateTempDirectory temp, string gnupgHome, string rpmHome, string gpgPath, string keyId,
        string? passphrasePath, string armoredPublicKeyPath, string binaryPublicKeyPath, IReadOnlyDictionary<string, string> environment )
    {
        _temp = temp;
        _gnupgHome = gnupgHome;
        _rpmHome = rpmHome;
        _gpgPath = gpgPath;
        _keyId = keyId;
        _passphrasePath = passphrasePath;
        ArmoredPublicKeyPath = armoredPublicKeyPath;
        BinaryPublicKeyPath = binaryPublicKeyPath;
        _environment = environment;
    }

    internal string ArmoredPublicKeyPath { get; }

    internal string BinaryPublicKeyPath { get; }

    internal static async Task<PackageRepoSigning?> CreateAsync( IReadOnlyDictionary<string, string> environment )
    {
        ArgumentNullException.ThrowIfNull( environment );

        PackagingSecrets.RequireLinux( );

        var encodedKey = environment.GetValueOrDefault( LocalNames.PrivateKeyVariable );
        if ( string.IsNullOrWhiteSpace( encodedKey ) )
        {
            return null;
        }

        var gpgPath = PackagingSecrets.FindExecutable( LocalNames.GpgExecutable, environment );
        if ( gpgPath is null )
        {
            throw new InvalidOperationException( $"Could not find {LocalNames.GpgExecutable} on PATH." );
        }

        var temp = new PackagingSecrets.PrivateTempDirectory( LocalNames.TempPrefix );
        try
        {
            return await InitializeAsync( temp, gpgPath, encodedKey, environment )
                .ConfigureAwait( false );
        }
        catch
        {
            temp.Dispose( );

            throw;
        }
    }

    internal async Task SignRpm( string rpmPath )
    {
        var environment = new Dictionary<string, string>( _environment, StringComparer.Ordinal )
        {
            [LocalNames.HomeVariable] = _rpmHome,
            [LocalNames.GnuPgHomeVariable] = _gnupgHome
        };

        var result = await ToolProcess
            .Run( LocalNames.RpmsignExecutable, ["--addsign", rpmPath], environment: environment )
            .ConfigureAwait( false );

        if ( result.ExitCode != 0 )
        {
            throw new IOException( $"rpmsign --addsign exited {result.ExitCode}: {result.Error.Trim( )}" );
        }
    }

    internal async Task ClearSign( string inputPath, string outputPath )
    {
        List<string> arguments = ["--batch", "--yes", "--pinentry-mode", "loopback"];
        AddPassphraseFile( arguments, _passphrasePath );
        arguments.AddRange( ["--local-user", _keyId, "--clearsign", "-o", outputPath, inputPath] );

        await RunGpg( arguments, "clearsign" )
            .ConfigureAwait( false );
    }

    internal async Task DetachSignAscii( string inputPath, string outputPath )
    {
        List<string> arguments = ["--batch", "--yes", "--pinentry-mode", "loopback"];
        AddPassphraseFile( arguments, _passphrasePath );
        arguments.AddRange( ["--local-user", _keyId, "--detach-sign", "--armor", "-o", outputPath, inputPath] );

        await RunGpg( arguments, "detach-sign" )
            .ConfigureAwait( false );
    }

    public void Dispose( ) => _temp.Dispose( );

    private static async Task<PackageRepoSigning> InitializeAsync( PackagingSecrets.PrivateTempDirectory temp, string gpgPath, string encodedKey,
        IReadOnlyDictionary<string, string> environment )
    {
        var gnupgHome = PackagingSecrets.CreatePrivateDirectory( Path.Combine( temp.Root, LocalNames.GnupgFolder ) );
        var rpmHome = PackagingSecrets.CreatePrivateDirectory( Path.Combine( temp.Root, LocalNames.RpmHomeFolder ) );
        var gpgEnvironment = new Dictionary<string, string>( environment, StringComparer.Ordinal )
        {
            [LocalNames.GnuPgHomeVariable] = gnupgHome
        };

        string? passphrasePath = null;
        var passphrase = environment.GetValueOrDefault( LocalNames.PassphraseVariable );
        if ( !string.IsNullOrEmpty( passphrase ) )
        {
            passphrasePath = Path.Combine( temp.Root, LocalNames.PassphraseFile );
            PackagingSecrets.WriteSecretFile( passphrasePath, PackagingSecrets.EnsureTrailingNewline( passphrase ) );
        }

        await ImportPrivateKeyAsync( temp.Root, gpgPath, encodedKey, passphrasePath, gpgEnvironment )
            .ConfigureAwait( false );

        var keyId = await ResolveKeyIdAsync( gpgPath, environment, gpgEnvironment )
            .ConfigureAwait( false );

        var armoredPath = Path.Combine( temp.Root, LocalNames.PublicKeyAsc );
        var binaryPath = Path.Combine( temp.Root, LocalNames.PublicKeyGpg );
        var session = new PackageRepoSigning( temp, gnupgHome, rpmHome, gpgPath, keyId, passphrasePath, armoredPath, binaryPath, environment );

        await session.ExportPublicKeysAsync( )
            .ConfigureAwait( false );

        var rpmMajor = await ReadRpmMajorVersionAsync( environment )
            .ConfigureAwait( false );

        WriteRpmMacros( Path.Combine( rpmHome, LocalNames.RpmMacrosFile ), keyId, gnupgHome, gpgPath, passphrasePath, rpmMajor );

        return session;
    }

    private static async Task ImportPrivateKeyAsync( string tempRoot, string gpgPath, string encodedKey, string? passphrasePath,
        IReadOnlyDictionary<string, string> gpgEnvironment )
    {
        byte[] keyBytes;
        try
        {
            keyBytes = Convert.FromBase64String( encodedKey );
        }
        catch ( FormatException )
        {
            throw new InvalidDataException( $"{LocalNames.PrivateKeyVariable} is not valid base64." );
        }

        var keyFile = Path.Combine( tempRoot, LocalNames.PrivateKeyFile );
        PackagingSecrets.WriteSecretBytes( keyFile, keyBytes );
        try
        {
            List<string> arguments = ["--batch", "--pinentry-mode", "loopback"];
            AddPassphraseFile( arguments, passphrasePath );
            arguments.AddRange( ["--import", keyFile] );

            var result = await ToolProcess
                .Run( gpgPath, arguments, environment: gpgEnvironment )
                .ConfigureAwait( false );

            if ( result.ExitCode != 0 )
            {
                throw new IOException( $"gpg --import exited {result.ExitCode}: {result.Error.Trim( )}" );
            }
        }
        finally
        {
            if ( File.Exists( keyFile ) )
            {
                File.Delete( keyFile );
            }
        }
    }

    private static async Task<string> ResolveKeyIdAsync( string gpgPath, IReadOnlyDictionary<string, string> environment,
        IReadOnlyDictionary<string, string> gpgEnvironment )
    {
        var configured = environment
            .GetValueOrDefault( LocalNames.KeyIdVariable )
            ?.Trim( );

        if ( !string.IsNullOrEmpty( configured ) )
        {
            return configured;
        }

        var result = await ToolProcess
            .Run( gpgPath, ["--batch", "--list-secret-keys", "--with-colons"], environment: gpgEnvironment )
            .ConfigureAwait( false );

        if ( result.ExitCode != 0 )
        {
            throw new IOException( $"gpg --list-secret-keys exited {result.ExitCode}: {result.Error.Trim( )}" );
        }

        foreach ( var line in result.Output.Split( '\n' ) )
        {
            if ( !line.StartsWith( LocalNames.SecretKeyPrefix, StringComparison.Ordinal ) )
            {
                continue;
            }

            var fields = line.Split( ':' );
            if ( fields.Length > LocalNames.KeyIdFieldIndex && !string.IsNullOrWhiteSpace( fields[LocalNames.KeyIdFieldIndex] ) )
            {
                return fields[LocalNames.KeyIdFieldIndex];
            }
        }

        throw new InvalidDataException( "No secret GPG key ID was found after importing the signing key." );
    }

    private async Task ExportPublicKeysAsync( )
    {
        await RunGpg( ["--batch", "--yes", "--export", "--armor", "-o", ArmoredPublicKeyPath, _keyId], "export --armor" )
            .ConfigureAwait( false );

        await RunGpg( ["--batch", "--yes", "--export", "-o", BinaryPublicKeyPath, _keyId], "export" )
            .ConfigureAwait( false );

        RequireNonEmptyFile( ArmoredPublicKeyPath, "armored public key" );
        RequireNonEmptyFile( BinaryPublicKeyPath, "binary public key" );
    }

    private void RequireNonEmptyFile( string path, string label )
    {
        if ( !File.Exists( path ) || new FileInfo( path ).Length == 0 )
        {
            throw new InvalidDataException( $"GPG key {_keyId} exported an empty {label}." );
        }
    }

    private static async Task<int> ReadRpmMajorVersionAsync( IReadOnlyDictionary<string, string> environment )
    {
        var result = await ToolProcess
            .Run( LocalNames.RpmExecutable, ["--version"], environment: environment )
            .ConfigureAwait( false );

        if ( result.ExitCode != 0 )
        {
            throw new IOException( $"rpm --version exited {result.ExitCode}: {result.Error.Trim( )}" );
        }

        var match = RpmVersionPattern( )
            .Match( result.Output );

        if ( !match.Success )
        {
            throw new InvalidDataException( $"Could not parse rpm major version from: {result.Output.Trim( )}" );
        }

        return int.Parse( match.Groups[1].Value, CultureInfo.InvariantCulture );
    }

    private static void WriteRpmMacros( string macrosPath, string keyId, string gnupgHome, string gpgPath, string? passphrasePath, int rpmMajor )
    {
        var passphraseArg = passphrasePath is null ? "" : " --passphrase-file " + passphrasePath;
        var text = new StringBuilder( );
        text.Append( CultureInfo.InvariantCulture, $"%_signature gpg\n" );
        text.Append( CultureInfo.InvariantCulture, $"%_gpg_name {keyId}\n" );
        text.Append( CultureInfo.InvariantCulture, $"%_gpg_path {gnupgHome}\n" );
        text.Append( CultureInfo.InvariantCulture, $"%__gpg {gpgPath}\n" );

        if ( rpmMajor >= LocalNames.RpmModernMajorVersion )
        {
            text.Append( CultureInfo.InvariantCulture, $"%_openpgp_sign_id {keyId}\n" );
            text.Append( CultureInfo.InvariantCulture, $"%_gpg_sign_cmd_extra_args --batch --pinentry-mode loopback{passphraseArg}\n" );
        }
        else
        {
            var signCmd = $"%{{__gpg}} --batch --pinentry-mode loopback{passphraseArg} --no-armor --detach-sign --sign";
            text.Append( CultureInfo.InvariantCulture, $"%__gpg_sign_cmd {signCmd} --local-user \"%{{_gpg_name}}\" " );
            text.Append( "--output %{__signature_filename} %{__plaintext_filename}\n" );
        }

        PackagingSecrets.WriteSecretFile( macrosPath, text.ToString( ) );
    }

    private async Task RunGpg( IEnumerable<string> arguments, string description )
    {
        var environment = new Dictionary<string, string>( _environment, StringComparer.Ordinal )
        {
            [LocalNames.GnuPgHomeVariable] = _gnupgHome
        };

        var result = await ToolProcess
            .Run( _gpgPath, arguments, environment: environment )
            .ConfigureAwait( false );

        if ( result.ExitCode != 0 )
        {
            throw new IOException( $"gpg {description} exited {result.ExitCode}: {result.Error.Trim( )}" );
        }
    }

    private static void AddPassphraseFile( List<string> arguments, string? passphrasePath )
    {
        if ( passphrasePath is not null )
        {
            arguments.Add( "--passphrase-file" );
            arguments.Add( passphrasePath );
        }
    }

    [GeneratedRegex( @"([0-9]+)(?:\.[0-9]+)+", RegexOptions.CultureInvariant )]
    private static partial Regex RpmVersionPattern( );
}

file static class LocalNames
{
    internal const string PrivateKeyVariable = "PACKAGE_REPO_GPG_PRIVATE_KEY_B64";

    internal const string PassphraseVariable = "PACKAGE_REPO_GPG_PASSPHRASE";

    internal const string KeyIdVariable = "PACKAGE_REPO_GPG_KEY_ID";

    internal const string GnuPgHomeVariable = "GNUPGHOME";

    internal const string HomeVariable = "HOME";

    internal const string GpgExecutable = "gpg";

    internal const string RpmExecutable = "rpm";

    internal const string RpmsignExecutable = "rpmsign";

    internal const string TempPrefix = "smtool-repo-sign-";

    internal const string GnupgFolder = "gnupg";

    internal const string RpmHomeFolder = "rpm-home";

    internal const string PassphraseFile = "passphrase";

    internal const string PrivateKeyFile = "private-key.gpg";

    internal const string PublicKeyAsc = "public-key.asc";

    internal const string PublicKeyGpg = "public-key.gpg";

    internal const string RpmMacrosFile = ".rpmmacros";

    internal const string SecretKeyPrefix = "sec:";

    internal const int KeyIdFieldIndex = 4;

    internal const int RpmModernMajorVersion = 6;
}
