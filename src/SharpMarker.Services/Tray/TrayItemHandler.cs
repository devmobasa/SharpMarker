using SharpMarker.Config;
using Tmds.DBus.Protocol;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Tray;

internal sealed class TrayItemHandler( StatusNotifierTray tray ) : IPathMethodHandler
{
    public string Path => StatusNotifierTray.ItemPath;

    public bool HandlesChildPaths => false;

    public ValueTask HandleMethodAsync( MethodContext context )
    {
        var state = tray.Snapshot;
        var icons = TrayIcons.For( state.State );
        var properties = new Dictionary<string, VariantValue>
        {
            [LocalNames.Category] = "ApplicationStatus",
            [LocalNames.Id] = ConfigTokens.ProtocolNames.AppId,
            [LocalNames.Title] = BuildInfo.ProductName,
            [PropertyNames.Status] = "Active",
            [LocalNames.WindowId] = 0u,
            [LocalNames.IconName] = "",
            [LocalNames.IconPixmap] = icons,
            [LocalNames.OverlayIconName] = "",
            [LocalNames.OverlayIconPixmap] = new Tmds.DBus.Protocol.Array<Struct<int, int, Tmds.DBus.Protocol.Array<byte>>>( ),
            [LocalNames.AttentionIconName] = "",
            [LocalNames.AttentionIconPixmap] = icons,
            [LocalNames.AttentionMovieName] = "",
            [PropertyNames.IconThemePath] = "",
            [LocalNames.ToolTip] = VariantValue.Struct( "", icons, BuildInfo.ProductName, state.Description ),
            [LocalNames.ItemIsMenu] = false,
            [ConfigTokens.PropertyNames.Menu] = new ObjectPath( StatusNotifierTray.MenuPath )
        };

        if ( TrayProperties.Handle( context, StatusNotifierTray.ItemInterface, properties ) )
        {
            return ValueTask.CompletedTask;
        }

        if ( context.Request.InterfaceAsString == StatusNotifierTray.ItemInterface )
        {
            switch (context.Request.MemberAsString, context.Request.SignatureAsString)
            {
                case (LocalNames.Activate, LocalNames.Ii ):
                    tray.Activate( 1 );
                    TrayProperties.EmptyReply( context );

                    break;
                case (LocalNames.ContextMenu or LocalNames.SecondaryActivate, LocalNames.Ii ):
                case (LocalNames.Scroll, TokenNames.Is ):
                    TrayProperties.EmptyReply( context );

                    break;
                default:
                    context.ReplyUnknownMethodError( );

                    break;
            }
        }
        else
        {
            context.ReplyUnknownMethodError( );
        }

        return ValueTask.CompletedTask;
    }
}

file static class LocalNames
{
    internal const string Activate = "Activate";

    internal const string AttentionIconName = "AttentionIconName";

    internal const string AttentionIconPixmap = "AttentionIconPixmap";

    internal const string AttentionMovieName = "AttentionMovieName";

    internal const string Category = "Category";

    internal const string ContextMenu = "ContextMenu";

    internal const string IconName = "IconName";

    internal const string IconPixmap = "IconPixmap";

    internal const string Id = "Id";

    internal const string Ii = "ii";

    internal const string ItemIsMenu = "ItemIsMenu";

    internal const string OverlayIconName = "OverlayIconName";

    internal const string OverlayIconPixmap = "OverlayIconPixmap";

    internal const string Scroll = "Scroll";

    internal const string SecondaryActivate = "SecondaryActivate";

    internal const string Title = "Title";

    internal const string ToolTip = "ToolTip";

    internal const string WindowId = "WindowId";
}
