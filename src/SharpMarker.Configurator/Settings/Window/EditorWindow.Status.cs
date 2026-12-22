namespace SharpMarker.Configurator;

public sealed partial class EditorWindow
{
    /// <summary>Brings the save bar, the pages' markers and the sidebar up to date with what the session holds.</summary>
    private void RefreshStatus( )
    {
        _statusStale = false;
        ShowBusy( _session.Save.IsBusy );
        Saving.Bar.Refresh( );
        RefreshMarkers( );
        UpdateSidebarStatus( );
    }
}
