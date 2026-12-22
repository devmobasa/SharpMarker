using System.Collections.Immutable;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewRecovery
{
    private readonly PreviewSettingsQueue _settingsSaves;

    private ImmutableArray<CatalogueEntry> _recoveryNotices = [];

    private void AddRecoveryNotice( CatalogueEntry entry )
    {
        _recoveryNotices = [entry, .. _recoveryNotices.Take( RecoveryNoticeLimits.MaximumNotices - 1 )];
        _session.ShowRecoveryNotices( _recoveryNotices.Length );
    }

    private static ImmutableArray<CatalogueEntry> FindRecoveryNotices( SessionCatalogue catalogue, params string[] directories )
    {
        var found = ImmutableArray.CreateBuilder<CatalogueEntry>( );
        var scanned = new HashSet<string>( SessionStore.PathComparer );
        foreach ( var directory in directories.Distinct( SessionStore.PathComparer ) )
        {
            try
            {
                var canonical = NativeFiles.ResolvePath( directory );
                if ( !scanned.Add( canonical ) )
                {
                    continue;
                }

                found.AddRange( RecoverySessions.Discover( canonical, catalogue ) );
            }
            catch ( Exception error ) when ( error is ArgumentException or IOException or UnauthorizedAccessException )
            {
                // An unavailable folder must not hide copies from the other folders, as on Linux.
            }
        }

        return found
            .DistinctBy( entry => entry.Path, SessionStore.PathComparer )
            .Take( RecoveryNoticeLimits.MaximumNotices )
            .ToImmutableArray( );
    }

    internal void DismissNotices( )
    {
        var dismissed = _recoveryNotices;
        _recoveryNotices = [];
        foreach ( var entry in dismissed )
        {
            // Only the displayed independent copies are acknowledged; recovery checkpoints and drawing bytes stay untouched.
            _settingsSaves.Save( HostSetting.RecoveryNotice, ( ) => RecoverySessions.Acknowledge( entry.Path ) );
        }
    }
}

file static class RecoveryNoticeLimits
{
    internal const int MaximumNotices = 20;
}
