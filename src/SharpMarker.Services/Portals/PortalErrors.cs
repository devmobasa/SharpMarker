namespace SharpMarker.Services.Portals;

/// <summary>The one policy for which D-Bus error replies mean the portal or method is missing, so a caller may use another route.</summary>
internal static class PortalErrors
{
    internal static bool IsUnavailable( string name ) => IsInterfaceMissing( name ) || name is ProtocolNames.OrgFreedesktopDBusErrorServiceUnknown
        or ProtocolNames.OrgFreedesktopDBusErrorNameHasNoOwner
        or ProtocolNames.OrgFreedesktopDBusErrorUnknownObject;

    /// <summary>The portal answers, but does not offer the interface; its other interfaces may still work.</summary>
    internal static bool IsInterfaceMissing( string name ) =>
        name is ProtocolNames.OrgFreedesktopDBusErrorUnknownInterface or ProtocolNames.OrgFreedesktopDBusErrorUnknownMethod;
}
