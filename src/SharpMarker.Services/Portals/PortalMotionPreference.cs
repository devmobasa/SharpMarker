using Tmds.DBus.Protocol;

namespace SharpMarker.Services.Portals;

/// <summary>
/// Whether the desktop asks applications to reduce motion, read once through the desktop portal's Settings interface. The standard
/// <c>org.freedesktop.appearance reduced-motion</c> key answers first; a portal without it falls back to GNOME's
/// <c>org.gnome.desktop.interface enable-animations</c>, which the GNOME and GTK portal backends serve. No session bus, no portal,
/// neither key, or no answer within the timeout counts as no preference, so motion stays on.
/// </summary>
public static partial class PortalMotionPreference
{
    private const string PortalService = "org.freedesktop.portal.Desktop";

    private const string PortalPath = "/org/freedesktop/portal/desktop";

    private const string SettingsInterface = "org.freedesktop.portal.Settings";

    private const string ReadOne = "ReadOne";

    private const string NamespaceAndKey = "ss";

    private const string Appearance = "org.freedesktop.appearance";

    private const string ReducedMotion = "reduced-motion";

    private const string GnomeInterface = "org.gnome.desktop.interface";

    private const string EnableAnimations = "enable-animations";

    /// <summary>The <c>reduced-motion</c> value that asks for reduced motion; 0 is no preference and other values count as none.</summary>
    private const uint ReducedMotionRequested = 1;

    private const int TimeoutSeconds = 2;

    /// <summary>The standard key when the portal has it, else whether GNOME's animations are switched off.</summary>
    private static async Task<bool> AsksForReducedMotionAsync( DBusConnection connection, CancellationToken stop )
    {
        var standard = await ReadAsync( connection, Appearance, ReducedMotion, stop )
            .ConfigureAwait( false );

        if ( standard is { Type: VariantValueType.UInt32 } )
        {
            return standard.Value.GetUInt32( ) == ReducedMotionRequested;
        }

        var animations = await ReadAsync( connection, GnomeInterface, EnableAnimations, stop )
            .ConfigureAwait( false );

        return animations is { Type: VariantValueType.Bool } && !animations.Value.GetBool( );
    }

    /// <summary>One setting's value, or null when the portal does not know the namespace or key.</summary>
    private static async Task<VariantValue?> ReadAsync( DBusConnection connection, string space, string key, CancellationToken stop )
    {
        try
        {
            return await connection
                .CallMethodAsync( ReadCall( connection, space, key ), static ( message, _ ) => message
                    .GetBodyReader( )
                    .ReadVariantValue( ) )
                .WaitAsync( TimeSpan.FromSeconds( TimeoutSeconds ), stop )
                .ConfigureAwait( false );
        }
        catch ( DBusErrorReplyException )
        {
            return null;
        }
    }

    private static MessageBuffer ReadCall( DBusConnection connection, string space, string key )
    {
        var writer = connection.GetMessageWriter( );
        try
        {
            writer.WriteMethodCallHeader( PortalService, PortalPath, SettingsInterface, ReadOne, NamespaceAndKey );
            writer.WriteString( space );
            writer.WriteString( key );

            return writer.CreateMessage( );
        }
        finally
        {
            writer.Dispose( );
        }
    }
}
