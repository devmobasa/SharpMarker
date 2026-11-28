using SharpMarker.Config;
using SharpMarker.Domain;
using Tmds.DBus.Protocol;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Portals;

public sealed record DesktopAppearance( bool Light = false, string? Accent = null, bool ReducedMotion = false )
{
    public AppConfig Apply( AppConfig config ) => config with
    {
        Ui = config.Ui with { DesktopLight = Light, DesktopAccent = Accent, DesktopReducedMotion = ReducedMotion }
    };
}

public static partial class PortalMotionPreference
{
    private const string ColorScheme = "color-scheme";

    private const string AccentColor = "accent-color";

    private const uint PreferLight = 2;

    private const int RgbChannels = 3;

    public static async Task<DesktopAppearance> ReadAppearanceAsync( string? busAddress = null, CancellationToken stop = default )
    {
        var address = busAddress ?? Environment.GetEnvironmentVariable( ConfigTokens.EnvironmentNames.DBUSSESSIONBUSADDRESS );
        if ( string.IsNullOrWhiteSpace( address ) )
        {
            return new( );
        }

        try
        {
            using var connection = new DBusConnection( address );
            await connection
                .ConnectAsync( )
                .AsTask( )
                .WaitAsync( TimeSpan.FromSeconds( TimeoutSeconds ), stop )
                .ConfigureAwait( false );

            var scheme = await ReadAsync( connection, Appearance, ColorScheme, stop )
                .ConfigureAwait( false );

            var accent = await ReadAsync( connection, Appearance, AccentColor, stop )
                .ConfigureAwait( false );

            var reduced = await AsksForReducedMotionAsync( connection, stop )
                .ConfigureAwait( false );

            return new( scheme is { Type: VariantValueType.UInt32 } && scheme.Value.GetUInt32( ) == PreferLight, ReadAccent( accent ), reduced );
        }
        catch ( Exception error ) when ( error is DBusExceptionBase or IOException or TimeoutException or OperationCanceledException
                                         or System.Net.Sockets.SocketException )
        {
            return new( );
        }
    }

    private static string? ReadAccent( VariantValue? value )
    {
        if ( value is not { Type: VariantValueType.Struct } rgb || rgb.Count != RgbChannels )
        {
            return null;
        }

        Span<byte> channels = stackalloc byte[RgbChannels];
        for ( var index = 0; index < RgbChannels; index++ )
        {
            var item = rgb.GetItem( index );
            if ( item.Type != VariantValueType.Double || !double.IsFinite( item.GetDouble( ) ) || item.GetDouble( ) is < 0 or > 1 )
            {
                return null;
            }

            channels[index] = ( byte ) Math.Round( item.GetDouble( ) * byte.MaxValue );
        }

        return new Rgba( channels[0], channels[1], channels[2] ).ToHex( );
    }
}
