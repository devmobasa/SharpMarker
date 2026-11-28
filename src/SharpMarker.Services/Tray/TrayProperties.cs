using Tmds.DBus.Protocol;

namespace SharpMarker.Services.Tray;

internal static class TrayProperties
{
    internal static bool Handle( MethodContext context, string contract, Dictionary<string, VariantValue> properties )
    {
        if ( TrayIntrospection.Handle( context, contract == StatusNotifierTray.MenuInterface ) )
        {
            return true;
        }

        if ( context.Request.InterfaceAsString != ProtocolNames.OrgFreedesktopDBusProperties )
        {
            return false;
        }

        if ( context.Request.SignatureAsString is not (LocalNames.S or LocalNames.Ss) )
        {
            context.ReplyUnknownMethodError( );

            return true;
        }

        var reader = context.Request.GetBodyReader( );
        if ( reader.ReadString( ) != contract )
        {
            context.ReplyError( ProtocolNames.OrgFreedesktopDBusErrorUnknownInterface, "Unknown interface" );

            return true;
        }

        switch ( context.Request.MemberAsString )
        {
            case LocalNames.GetAll when context.Request.SignatureAsString == LocalNames.S:
                using ( var writer = context.CreateReplyWriter( ProtocolNames.ASv ) )
                {
                    writer.WriteDictionary( properties );
                    context.Reply( writer.CreateMessage( ) );
                }

                break;
            case LocalNames.Get when context.Request.SignatureAsString == LocalNames.Ss:
                if ( properties.TryGetValue( reader.ReadString( ), out var value ) )
                {
                    using var writer = context.CreateReplyWriter( ProtocolNames.V );
                    writer.WriteVariant( value );
                    context.Reply( writer.CreateMessage( ) );
                }
                else
                {
                    context.ReplyError( LocalNames.OrgFreedesktopDBusErrorUnknownProperty, "Unknown property" );
                }

                break;
            default:
                context.ReplyUnknownMethodError( );

                break;
        }

        return true;
    }

    internal static void EmptyReply( MethodContext context )
    {
        using var writer = context.CreateReplyWriter( "" );
        context.Reply( writer.CreateMessage( ) );
    }
}

file static class LocalNames
{
    internal const string Get = "Get";

    internal const string GetAll = "GetAll";

    internal const string OrgFreedesktopDBusErrorUnknownProperty = "org.freedesktop.DBus.Error.UnknownProperty";

    internal const string S = "s";

    internal const string Ss = "ss";
}
