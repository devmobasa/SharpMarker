using SharpMarker.Services.Portals;

namespace SharpMarker.App;

internal sealed partial class SettingsCoordinator
{
    private DesktopAppearance _appearance = new( );

    private int _appearanceRead;

    /// <summary>Asks the desktop portal for the appearance; only the latest read is applied.</summary>
    internal void ReadAppearance( )
    {
        var read = ++_appearanceRead;
        context.Jobs.Start( OwnerJob.Appearance, async stop =>
        {
            var appearance = await PortalMotionPreference
                .ReadAppearanceAsync( stop: stop )
                .ConfigureAwait( false );

            if ( stop.IsCancellationRequested )
            {
                return;
            }

            _post( new AppearanceObserved( appearance, read ) );
        } );
    }

    /// <summary>The desktop appearance read last; an older read that answers late changes nothing.</summary>
    private void ObserveAppearance( AppearanceObserved observed )
    {
        if ( observed.Read == _appearanceRead )
        {
            ApplyAppearance( observed.Appearance );
        }
    }

    /// <summary>
    /// Follows the desktop without a reload, which would cancel a stroke under way and put the remembered toolbar back to the configured one.
    /// An unchanged answer, as after every start and reload, changes nothing.
    /// </summary>
    private void ApplyAppearance( DesktopAppearance appearance )
    {
        _appearance = appearance;
        Adopt( appearance.Apply( Config ) );
        if ( _controller.ApplyDesktopAppearance( appearance.Light, appearance.Accent, appearance.ReducedMotion ) )
        {
            _host.Overlay?.RequestFrame( );
        }
    }
}
