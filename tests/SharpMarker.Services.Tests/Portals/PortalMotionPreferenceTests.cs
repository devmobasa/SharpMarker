using SharpMarker.Services.Portals;
using SharpMarker.TestSupport;
using Tmds.DBus.Protocol;

namespace SharpMarker.Services.Tests;

/// <summary>
/// Reduced motion from the desktop portal's Settings: the standard <c>org.freedesktop.appearance reduced-motion</c> key first, GNOME's
/// <c>enable-animations</c> when the portal lacks it, and no preference whenever the portal cannot tell.
/// </summary>
[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
[Collection( ReceivedCommandSocketCollection.Name )]
public sealed partial class PortalMotionPreferenceTests
{
    private const string Appearance = "org.freedesktop.appearance";

    private const string Gnome = "org.gnome.desktop.interface";

    [Theory( Timeout = 10_000 )]
    [InlineData( 1u, null, true )]
    [InlineData( 0u, false, false )]
    [InlineData( 7u, null, false )]
    [InlineData( null, false, true )]
    [InlineData( null, true, false )]
    [InlineData( null, null, false )]
    public async Task TheStandardKeyAnswersFirstAndGnomesAnimationsAnswerWhenItIsMissing( uint? reducedMotion, bool? animations, bool reduced )
    {
        using var bus = PrivateBus.Start( );
        var settings = new Dictionary<(string, string), object>( );
        if ( reducedMotion is { } value )
        {
            settings[(Appearance, "reduced-motion")] = value;
        }

        if ( animations is { } enabled )
        {
            settings[(Gnome, "enable-animations")] = enabled;
        }

        using var portal = await StandInSettingsPortal.StartAsync( bus.Address, settings );

        var appearance = await PortalMotionPreference.ReadAppearanceAsync( bus.Address, TestContext.Current.CancellationToken );

        Assert.Equal( reduced, appearance.ReducedMotion );
    }

    [Fact( Timeout = 10_000 )]
    public async Task ABusWithoutAPortalMeansNoPreference( )
    {
        using var bus = PrivateBus.Start( );

        var appearance = await PortalMotionPreference.ReadAppearanceAsync( bus.Address, TestContext.Current.CancellationToken );

        Assert.False( appearance.ReducedMotion );
    }

    [Fact]
    public async Task NoSessionBusMeansNoPreference( )
    {
        var appearance = await PortalMotionPreference.ReadAppearanceAsync( " ", TestContext.Current.CancellationToken );

        Assert.False( appearance.ReducedMotion );
    }

    /// <summary>Owns the portal's name on a private bus and answers <c>Settings.ReadOne</c> from a table, as xdg-desktop-portal does.</summary>
    private sealed class StandInSettingsPortal( DBusConnection connection, Dictionary<(string, string), object> settings ) : IPathMethodHandler, IDisposable
    {
        public string Path => "/org/freedesktop/portal/desktop";

        public bool HandlesChildPaths => false;

        public static async Task<StandInSettingsPortal> StartAsync( string address, Dictionary<(string, string), object> settings )
        {
            var connection = new DBusConnection( address );
            await connection.ConnectAsync( );
            var portal = new StandInSettingsPortal( connection, settings );
            connection.AddMethodHandler( portal );
            await connection.RequestNameAsync( "org.freedesktop.portal.Desktop" );
            await Task.Yield( );

            return portal;
        }

        public ValueTask HandleMethodAsync( MethodContext context )
        {
            var request = context.Request;
            if ( request is not { InterfaceAsString: "org.freedesktop.portal.Settings", MemberAsString: "ReadOne" } )
            {
                context.ReplyUnknownMethodError( );

                return ValueTask.CompletedTask;
            }

            var reader = request.GetBodyReader( );
            var space = reader.ReadString( );
            var key = reader.ReadString( );
            if ( !settings.TryGetValue( (space, key), out var value ) )
            {
                context.ReplyError( "org.freedesktop.portal.Error.NotFound", "Requested setting not found" );

                return ValueTask.CompletedTask;
            }

            using var writer = context.CreateReplyWriter( "v" );
            if ( value is VariantValue variant )
            {
                writer.WriteVariant( variant );
            }
            else if ( value is bool on )
            {
                writer.WriteVariantBool( on );
            }
            else
            {
                writer.WriteVariantUInt32( ( uint ) value );
            }

            context.Reply( writer.CreateMessage( ) );

            return ValueTask.CompletedTask;
        }

        public void Dispose( ) => connection.Dispose( );
    }
}
