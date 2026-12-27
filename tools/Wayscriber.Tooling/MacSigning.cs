using System.Buffers.Binary;
using System.Text.Json;

namespace Wayscriber.Tooling;

/// <summary>The App Store Connect API key notarytool signs in with: the .p8 key file, its key ID and the team's issuer ID.</summary>
public sealed record MacNotary( string Key, string KeyId, string Issuer );

/// <summary>One Mach-O file inside the bundle, and whether it is an executable, which takes the entitlements, or a library.</summary>
public sealed record MacCode( string Path, bool Executable );

/// <summary>
/// How a Mac build is signed. Without a Developer ID identity it is signed ad hoc, as a local build always was: Gatekeeper refuses it on
/// another Mac until the user allows it there, so its archive is named unsigned. With one, every Mach-O file is signed inside out with the
/// hardened runtime and a secure timestamp, the executables with the entitlements in <see cref="EntitlementsPath"/>, and the app is
/// notarized with an App Store Connect API key and stapled. Screen Recording permission follows the code signature: a Developer ID app
/// keeps it across updates, while an ad-hoc build does not carry it over and must be re-granted after each update.
/// </summary>
public sealed record MacSigning( string? Identity, string? Keychain, MacNotary? Notary )
{
    /// <summary>
    /// The signed executables' entitlements: JIT-compiled code alone, which the .NET runtime needs under the hardened runtime. Every
    /// bundled library is signed with the same identity, so library validation needs no exception, and the app sends no Apple events.
    /// </summary>
    public const string EntitlementsPath = "packaging/macos/Wayscriber.entitlements";

    public const string SignOption = "--sign";

    public const string KeychainOption = "--keychain";

    public const string NotaryKeyOption = "--notary-key";

    public const string NotaryKeyIdOption = "--notary-key-id";

    public const string NotaryIssuerOption = "--notary-issuer";

    /// <summary>notarytool's status of a submission that Apple accepted.</summary>
    public const string Accepted = "Accepted";

    private const string Notarytool = "notarytool";

    // Mach-O file types from mach-o/loader.h, and the headers' magic numbers as the first four bytes read them little-endian.
    private const uint ExecutableType = 2;

    private const uint ThinLittleEndian = 0xfeedfacf;

    private const uint ThinBigEndian = 0xcffaedfe;

    private const uint FatMagic = 0xbebafeca;

    private const uint Fat64Magic = 0xbfbafeca;

    private const int HeaderBytes = 16;

    private const int FileTypeOffset = 12;

    private const int FatHeaderBytes = 8;

    private const int FatOffsetField = 8;

    public static MacSigning AdHoc { get; } = new( null, null, null );

    /// <summary>True when the build is signed with a Developer ID and notarized, so Gatekeeper accepts it on any Mac.</summary>
    public bool IsNotarized => Identity is not null && Notary is not null;

    /// <summary>
    /// The signing the options ask for: ad hoc without <c>--sign</c>; with it, a Developer ID identity that the notary options must
    /// accompany, since a release signed for distribution is also notarized.
    /// </summary>
    public static MacSigning From( CommandArguments options )
    {
        var identity = options.Optional( SignOption );
        var keychain = options.Optional( KeychainOption );
        string?[] notary = [options.Optional( NotaryKeyOption ), options.Optional( NotaryKeyIdOption ), options.Optional( NotaryIssuerOption )];
        if ( identity is null )
        {
            if ( keychain is not null || notary.Any( value => value is not null ) )
            {
                throw new ArgumentException( $"{KeychainOption} and the notary options sign with a Developer ID; name it with {SignOption}." );
            }

            return AdHoc;
        }

        if ( notary is not [{ } key, { } keyId, { } issuer] )
        {
            throw new ArgumentException( $"{SignOption} needs {NotaryKeyOption}, {NotaryKeyIdOption} and {NotaryIssuerOption}: " +
                                         "an app signed with a Developer ID is notarized before it is archived." );
        }

        return new MacSigning( identity, keychain, new MacNotary( key, keyId, issuer ) );
    }

    /// <summary>
    /// The codesign arguments that sign the bundle at <paramref name="app"/> inside out: every nested Mach-O file, deepest first, then the
    /// bundle itself, which signs its main executable and seals the rest. Executables take the entitlements; libraries do not use any.
    /// </summary>
    public IReadOnlyList<string[]> Plan( string app, IEnumerable<MacCode> nested, string entitlements )
    {
        if ( Identity is not { } identity )
        {
            throw new InvalidOperationException( "Only a Developer ID signature is planned; an ad-hoc build signs each file as it is staged." );
        }

        var ordered = nested
            .OrderByDescending( code => Depth( code.Path ) )
            .ThenBy( code => code.Path, StringComparer.Ordinal );

        return
        [
            .. ordered.Select( code => Arguments( identity, code.Executable ? entitlements : null, code.Path ) ),
            Arguments( identity, entitlements, app )
        ];
    }

    /// <summary>notarytool's arguments to submit <paramref name="archive"/>, wait for Apple's verdict and print it as JSON.</summary>
    public string[] Submit( string archive ) => [Notarytool, "submit", archive, .. Credentials( ), "--wait", "--output-format", "json"];

    /// <summary>notarytool's arguments to print the log of submission <paramref name="id"/>, which names each problem Apple found.</summary>
    public string[] Log( string id ) => [Notarytool, "log", id, .. Credentials( )];

    /// <summary>
    /// The submission ID and status in notarytool's JSON answer to <see cref="Submit"/>, whatever its exit status; empty when it printed
    /// no such answer, so a failed submission still reports what it can.
    /// </summary>
    public static (string Id, string Status) Verdict( string json )
    {
        try
        {
            using var answer = JsonDocument.Parse( json );
            var root = answer.RootElement;
            if ( root.ValueKind != JsonValueKind.Object )
            {
                return ("", "");
            }

            return (Text( root, "id" ), Text( root, "status" ));
        }
        catch ( JsonException )
        {
            return ("", "");
        }
    }

    /// <summary>
    /// True when <paramref name="path"/> is a Mach-O executable rather than a library; a universal file is read from its first slice.
    /// </summary>
    public static bool IsExecutable( string path )
    {
        using var file = File.OpenRead( path );
        Span<byte> header = stackalloc byte[HeaderBytes];
        if ( file.Read( header ) != header.Length )
        {
            return false;
        }

        var magic = BinaryPrimitives.ReadUInt32LittleEndian( header );
        if ( magic is FatMagic or Fat64Magic )
        {
            file.Position = FirstSlice( file, magic == Fat64Magic );
            if ( file.Read( header ) != header.Length )
            {
                return false;
            }

            magic = BinaryPrimitives.ReadUInt32LittleEndian( header );
        }

        var type = magic switch
        {
            ThinLittleEndian => BinaryPrimitives.ReadUInt32LittleEndian( header[FileTypeOffset..] ),
            ThinBigEndian => BinaryPrimitives.ReadUInt32BigEndian( header[FileTypeOffset..] ),
            _ => 0u
        };

        return type == ExecutableType;
    }

    /// <summary>The offset of a universal file's first slice; universal headers are big-endian.</summary>
    private static long FirstSlice( FileStream file, bool wide )
    {
        Span<byte> entry = stackalloc byte[HeaderBytes];
        file.Position = FatHeaderBytes;
        file.ReadExactly( entry );

        var offset = entry[FatOffsetField..];

        return wide ? ( long ) BinaryPrimitives.ReadUInt64BigEndian( offset ) : BinaryPrimitives.ReadUInt32BigEndian( offset );
    }

    private string[] Arguments( string identity, string? entitlements, string path )
    {
        List<string> arguments = ["--force", "--timestamp", "--options", "runtime", "--sign", identity];
        if ( Keychain is not null )
        {
            arguments.AddRange( ["--keychain", Keychain] );
        }

        if ( entitlements is not null )
        {
            arguments.AddRange( ["--entitlements", entitlements] );
        }

        arguments.Add( path );

        return [.. arguments];
    }

    private string[] Credentials( )
    {
        if ( Notary is not { } notary )
        {
            throw new InvalidOperationException( "Notarization needs an App Store Connect API key." );
        }

        return ["--key", notary.Key, "--key-id", notary.KeyId, "--issuer", notary.Issuer];
    }

    private static string Text( JsonElement answer, string name ) =>
        answer.TryGetProperty( name, out var value ) && value.ValueKind == JsonValueKind.String ? value.GetString( ) ?? "" : "";

    private static int Depth( string path ) => path.Count( character => character == System.IO.Path.DirectorySeparatorChar );
}
