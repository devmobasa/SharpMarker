using Tmds.DBus.Protocol;

namespace SharpMarker.Services.Tray;

internal static class TrayIntrospection
{
    private const string Properties = """
                                      <interface name="org.freedesktop.DBus.Properties">
                                        <method name="Get"><arg type="s" direction="in"/><arg type="s" direction="in"/><arg type="v" direction="out"/></method>
                                        <method name="GetAll"><arg type="s" direction="in"/><arg type="a{sv}" direction="out"/></method>
                                      </interface>
                                      <interface name="org.freedesktop.DBus.Introspectable"><method name="Introspect"><arg type="s" direction="out"/></method></interface>
                                      <interface name="org.freedesktop.DBus.Peer"><method name="Ping"/></interface>
                                      """;

    private const string Item = """
                                <interface name="org.kde.StatusNotifierItem">
                                  <method name="Activate"><arg type="i" direction="in"/><arg type="i" direction="in"/></method>
                                  <method name="ContextMenu"><arg type="i" direction="in"/><arg type="i" direction="in"/></method>
                                  <method name="SecondaryActivate"><arg type="i" direction="in"/><arg type="i" direction="in"/></method>
                                  <method name="Scroll"><arg type="i" direction="in"/><arg type="s" direction="in"/></method>
                                  <property name="Category" type="s" access="read"/><property name="Id" type="s" access="read"/>
                                  <property name="Title" type="s" access="read"/><property name="Status" type="s" access="read"/>
                                  <property name="WindowId" type="u" access="read"/><property name="IconName" type="s" access="read"/>
                                  <property name="IconPixmap" type="a(iiay)" access="read"/><property name="IconThemePath" type="s" access="read"/>
                                  <property name="OverlayIconName" type="s" access="read"/><property name="OverlayIconPixmap" type="a(iiay)" access="read"/>
                                  <property name="AttentionIconName" type="s" access="read"/><property name="AttentionIconPixmap" type="a(iiay)" access="read"/>
                                  <property name="AttentionMovieName" type="s" access="read"/><property name="ToolTip" type="(sa(iiay)ss)" access="read"/>
                                  <property name="ItemIsMenu" type="b" access="read"/><property name="Menu" type="o" access="read"/>
                                  <signal name="NewIcon"/><signal name="NewToolTip"/>
                                </interface>
                                """;

    private const string Menu = """
                                <interface name="com.canonical.dbusmenu">
                                  <property name="Version" type="u" access="read"/><property name="TextDirection" type="s" access="read"/>
                                  <property name="Status" type="s" access="read"/><property name="IconThemePath" type="as" access="read"/>
                                  <method name="GetLayout"><arg type="i" direction="in"/><arg type="i" direction="in"/><arg type="as" direction="in"/>
                                    <arg type="u" direction="out"/><arg type="(ia{sv}av)" direction="out"/></method>
                                  <method name="GetGroupProperties"><arg type="ai" direction="in"/><arg type="as" direction="in"/><arg type="a(ia{sv})" direction="out"/></method>
                                  <method name="GetProperty"><arg type="i" direction="in"/><arg type="s" direction="in"/><arg type="v" direction="out"/></method>
                                  <method name="Event"><arg type="i" direction="in"/><arg type="s" direction="in"/><arg type="v" direction="in"/><arg type="u" direction="in"/></method>
                                  <method name="EventGroup"><arg type="a(isvu)" direction="in"/><arg type="ai" direction="out"/></method>
                                  <method name="AboutToShow"><arg type="i" direction="in"/><arg type="b" direction="out"/></method>
                                  <method name="AboutToShowGroup"><arg type="ai" direction="in"/><arg type="ai" direction="out"/><arg type="ai" direction="out"/></method>
                                  <signal name="LayoutUpdated"><arg type="u"/><arg type="i"/></signal>
                                </interface>
                                """;

    internal static bool Handle( MethodContext context, bool menu )
    {
        if ( context.Request is
            { InterfaceAsString: LocalNames.OrgFreedesktopDBusIntrospectable, MemberAsString: LocalNames.Introspect, SignatureAsString: null or "" } )
        {
            using var writer = context.CreateReplyWriter( ProtocolNames.S );
            writer.WriteString( LocalNames.Node + Properties + (menu ? Menu : Item) + LocalNames.JsonFieldsNode );
            context.Reply( writer.CreateMessage( ) );

            return true;
        }

        if ( context.Request is { InterfaceAsString: LocalNames.OrgFreedesktopDBusPeer, MemberAsString: LocalNames.Ping, SignatureAsString: null or "" } )
        {
            TrayProperties.EmptyReply( context );

            return true;
        }

        return false;
    }
}

file static class LocalNames
{
    internal const string Introspect = "Introspect";

    internal const string JsonFieldsNode = "</node>";

    internal const string Node = "<node>";

    internal const string OrgFreedesktopDBusIntrospectable = "org.freedesktop.DBus.Introspectable";

    internal const string OrgFreedesktopDBusPeer = "org.freedesktop.DBus.Peer";

    internal const string Ping = "Ping";
}
